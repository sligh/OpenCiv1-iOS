namespace OpenCiv1.Audio
{
	/// <summary>
	/// The sound chip of the AdLib card (Yamaha YM3812, OPL2): nine channels with two operators each.
	/// The formulas follow the published behavior of the chip.
	/// </summary>
	public class AdLibChip
	{
		/// <summary>Samples per second</summary>
		public const int Rate = 49716;

		private const int Silence = 0x1ff;

		private enum Stage { Attack, Decay, Sustain, Release }

		private class Operator
		{
			public int Phase, PhaseStep;
			public int Envelope = Silence;
			public Stage Stage = Stage.Release;
			public bool KeyOn;

			// From the registers
			public bool Tremolo, Vibrato, Sustained, ScaleRate;
			public int Multiple, ScaleLevel, Level, AttackRate, DecayRate, SustainLevel, ReleaseRate, Waveform;

			// Derived from the registers and the frequency
			public int Attenuation, RateOffset;

			public int Output, PreviousOutput;
		}

		private class Channel
		{
			public readonly Operator Modulator = new(), Carrier = new();
			public int Frequency, Block, Feedback;
			public bool KeyOn, Additive;
		}

		private static readonly ushort[] logSine = new ushort[256];
		private static readonly ushort[] power = new ushort[256];

		// Multiples of the frequency, doubled because of the first one which is a half
		private static readonly byte[] multiples = { 1, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20, 20, 24, 24, 30, 30 };
		private static readonly byte[] scaleLevels = { 0, 32, 40, 45, 48, 51, 53, 55, 56, 58, 59, 60, 61, 62, 63, 64 };
		private static readonly byte[] scaleShifts = { 8, 1, 2, 0 };

		// Steps of the envelope in eight periods, for the lowest two bits of the rate
		private static readonly byte[][] envelopeSteps =
		{
			new byte[] { 0, 1, 0, 1, 0, 1, 0, 1 }, new byte[] { 0, 1, 0, 1, 1, 1, 0, 1 },
			new byte[] { 0, 1, 1, 1, 0, 1, 1, 1 }, new byte[] { 0, 1, 1, 1, 1, 1, 1, 1 }
		};

		private readonly byte[] registers = new byte[256];
		private readonly Channel[] channels = Enumerable.Range(0, 9).Select(i => new Channel()).ToArray();
		private readonly Operator?[] operators = new Operator?[32];
		private readonly int[] operatorChannels = new int[32];
		private uint counter = 0;
		private int noise = 1;
		private int tremolo = 0;
		private bool rhythm = false;

		static AdLibChip()
		{
			for (int i = 0; i < 256; i++)
			{
				logSine[i] = (ushort)Math.Round(-Math.Log2(Math.Sin((i + 0.5) * Math.PI / 512)) * 256);
				power[i] = (ushort)(Math.Round(Math.Pow(2, (255 - i) / 256.0) * 1024));
			}
		}

		public AdLibChip()
		{
			for (int i = 0; i < 9; i++)
			{
				int slot = (i / 3 * 8) + (i % 3);
				this.operators[slot] = this.channels[i].Modulator;
				this.operators[slot + 3] = this.channels[i].Carrier;
				this.operatorChannels[slot] = this.operatorChannels[slot + 3] = i;
			}
		}

		public byte GetRegister(int register) => this.registers[register & 0xff];

		public void Write(int register, byte value)
		{
			this.registers[register & 0xff] = value;

			switch (register & 0xe0)
			{
				case 0x20: case 0x40: case 0x60: case 0x80: case 0xe0:
					if (this.operators[register & 0x1f] is Operator item)
					{
						WriteOperator(item, register & 0xe0, value);
						UpdateChannel(this.channels[this.operatorChannels[register & 0x1f]]);
					}
					break;

				case 0xa0:
					if (register == 0xbd)
					{
						WriteRhythm(value);
					}
					else if ((register & 0xf) < 9)
					{
						Channel channel = this.channels[register & 0xf];

						if (register < 0xb0)
						{
							channel.Frequency = (channel.Frequency & 0x300) | value;
						}
						else
						{
							channel.Frequency = (channel.Frequency & 0xff) | ((value & 3) << 8);
							channel.Block = (value >> 2) & 7;
							channel.KeyOn = (value & 0x20) != 0;
						}

						UpdateChannel(channel);
						UpdateKeys();
					}
					break;

				case 0xc0:
					if ((register & 0x1f) < 9)
					{
						this.channels[register & 0xf].Feedback = (value >> 1) & 7;
						this.channels[register & 0xf].Additive = (value & 1) != 0;
					}
					break;
			}
		}

		private static void WriteOperator(Operator item, int group, byte value)
		{
			switch (group)
			{
				case 0x20:
					item.Tremolo = (value & 0x80) != 0;
					item.Vibrato = (value & 0x40) != 0;
					item.Sustained = (value & 0x20) != 0;
					item.ScaleRate = (value & 0x10) != 0;
					item.Multiple = multiples[value & 15];
					break;

				case 0x40:
					item.ScaleLevel = value >> 6;
					item.Level = value & 0x3f;
					break;

				case 0x60:
					item.AttackRate = value >> 4;
					item.DecayRate = value & 15;
					break;

				case 0x80:
					item.SustainLevel = (value >> 4 == 15) ? 31 : value >> 4;
					item.ReleaseRate = value & 15;
					break;

				default:
					item.Waveform = value & 3;
					break;
			}
		}

		private void WriteRhythm(byte value)
		{
			this.rhythm = (value & 0x20) != 0;
			UpdateKeys();
		}

		private void UpdateChannel(Channel channel)
		{
			int keyCode = (channel.Block << 1) | ((this.registers[8] & 0x40) != 0 ? (channel.Frequency >> 8) & 1 : channel.Frequency >> 9);

			UpdateOperatorFrequency(channel, channel.Modulator, keyCode);
			UpdateOperatorFrequency(channel, channel.Carrier, keyCode);
		}

		private static void UpdateOperatorFrequency(Channel channel, Operator item, int keyCode)
		{
			int scale = Math.Max(0, (scaleLevels[channel.Frequency >> 6] << 2) - ((8 - channel.Block) << 5));
			item.Attenuation = (item.Level << 2) + (scale >> scaleShifts[item.ScaleLevel]);
			item.RateOffset = item.ScaleRate ? keyCode : keyCode >> 2;
			item.PhaseStep = ((channel.Frequency << channel.Block) * item.Multiple) >> 2;
		}

		private void UpdateKeys()
		{
			int drums = this.rhythm ? this.registers[0xbd] : 0;

			for (int i = 0; i < 9; i++)
			{
				// In the rhythm mode the last three channels are bass drum, hi-hat and snare drum, tom-tom and cymbal
				(int modulator, int carrier) = i switch { 6 => (0x10, 0x10), 7 => (0x01, 0x08), 8 => (0x04, 0x02), _ => (0, 0) };
				SetKey(this.channels[i].Modulator, this.channels[i].KeyOn || (drums & modulator) != 0);
				SetKey(this.channels[i].Carrier, this.channels[i].KeyOn || (drums & carrier) != 0);
			}
		}

		private static void SetKey(Operator item, bool on)
		{
			if (on && !item.KeyOn)
			{
				item.Stage = Stage.Attack;
				item.Phase = 0;

				if (item.AttackRate != 0 && (item.AttackRate * 4) + item.RateOffset >= 60)
				{
					item.Envelope = 0;
				}
			}
			else if (!on && item.KeyOn)
			{
				item.Stage = Stage.Release;
			}

			item.KeyOn = on;
		}

		/// <summary>
		/// The change of an envelope in this sample
		/// </summary>
		private int GetEnvelopeStep(Operator item, int registerRate)
		{
			if (registerRate == 0)
				return 0;

			int rate = (registerRate * 4) + item.RateOffset;

			if (rate > 63)
			{
				rate = 63;
			}

			int high = rate >> 2;
			byte[] steps = envelopeSteps[rate & 3];

			if (high < 12)
			{
				int shift = 12 - high;
				return ((this.counter & ((1u << shift) - 1)) != 0) ? 0 : steps[(this.counter >> shift) & 7];
			}

			// The fast rates change with every sample
			return (high == 15) ? 8 : (high == 12) ? steps[this.counter & 7] : (1 + steps[this.counter & 7]) << (high - 13);
		}

		private void UpdateEnvelope(Operator item)
		{
			switch (item.Stage)
			{
				case Stage.Attack:
					if (item.Envelope == 0)
					{
						item.Stage = Stage.Decay;
					}
					else if (item.AttackRate != 0 && (item.AttackRate * 4) + item.RateOffset >= 60)
					{
						item.Envelope = 0;
					}
					else
					{
						int attack = item.Envelope + ((~item.Envelope * GetEnvelopeStep(item, item.AttackRate)) >> 3);
						item.Envelope = (attack < 0) ? 0 : attack;
					}
					break;

				case Stage.Decay:
					if (item.Envelope >> 4 >= item.SustainLevel)
					{
						item.Stage = Stage.Sustain;
					}
					else
					{
						Fade(item, item.DecayRate);
					}
					break;

				case Stage.Sustain when item.Sustained:
					break;

				default:
					Fade(item, item.ReleaseRate);
					break;
			}
		}

		private void Fade(Operator item, int rate)
		{
			// No calls of the .NET library for each sample, they are slow if the library is interpreted
			int envelope = item.Envelope + GetEnvelopeStep(item, rate);
			item.Envelope = (envelope > Silence) ? Silence : envelope;
		}

		private int GetVibratoStep(Channel channel, Operator item)
		{
			int range = channel.Frequency >> 7;
			int position = (int)(this.counter >> 10) & 7;

			if ((position & 3) == 0)
			{
				range = 0;
			}
			else if ((position & 1) != 0)
			{
				range >>= 1;
			}

			if ((this.registers[0xbd] & 0x40) == 0)
			{
				range >>= 1;
			}

			int frequency = channel.Frequency + ((position & 4) != 0 ? -range : range);

			return ((frequency << channel.Block) * item.Multiple) >> 2;
		}

		private int Calculate(Operator item, int phase)
		{
			phase &= 0x3ff;
			int level = item.Envelope + item.Attenuation + (item.Tremolo ? this.tremolo : 0);

			if (level >= Silence)
				return 0;

			bool negative = (phase & 0x200) != 0;

			switch ((this.registers[1] & 0x20) != 0 ? item.Waveform : 0)
			{
				case 1:
					if (negative) return 0;
					break;

				case 2:
					negative = false;
					break;

				case 3:
					if ((phase & 0x100) != 0) return 0;
					negative = false;
					break;
			}

			int index = (phase & 0x100) != 0 ? ~phase & 0xff : phase & 0xff;
			int attenuation = logSine[index] + (level << 3);
			int value = (power[attenuation & 0xff] << 1) >> (attenuation >> 8);

			return negative ? -value : value;
		}

		private void UpdateOperator(Channel channel, Operator item)
		{
			UpdateEnvelope(item);
			item.Phase = (item.Phase + (item.Vibrato ? GetVibratoStep(channel, item) : item.PhaseStep)) & 0x7ffff;
		}

		/// <summary>
		/// Calculates the next sample
		/// </summary>
		public int NextSample()
		{
			this.counter++;

			if ((this.counter & 63) == 0)
			{
				int position = (int)(this.counter >> 6) % 210;
				this.tremolo = ((position < 105) ? position : 209 - position) >> ((this.registers[0xbd] & 0x80) != 0 ? 2 : 4);
			}

			int sum = 0;

			for (int i = 0; i < 9; i++)
			{
				Channel channel = this.channels[i];
				Operator modulator = channel.Modulator;
				Operator carrier = channel.Carrier;

				// Nothing to hear, the phases start again with the next key
				if (!modulator.KeyOn && !carrier.KeyOn && carrier.Envelope == Silence && modulator.Envelope == Silence && !(this.rhythm && i >= 6))
					continue;

				int feedback = (channel.Feedback == 0) ? 0 : (modulator.Output + modulator.PreviousOutput) >> (9 - channel.Feedback);
				modulator.PreviousOutput = modulator.Output;

				if (this.rhythm && i >= 7)
				{
					sum += CalculateDrums(i) * 2;
				}
				else
				{
					modulator.Output = Calculate(modulator, (modulator.Phase >> 9) + feedback);
					carrier.Output = Calculate(carrier, (carrier.Phase >> 9) + (channel.Additive ? 0 : modulator.Output));
					int output = carrier.Output + (channel.Additive && !(this.rhythm && i == 6) ? modulator.Output : 0);
					sum += (this.rhythm && i == 6) ? output * 2 : output;
				}

				UpdateOperator(channel, modulator);
				UpdateOperator(channel, carrier);
			}

			this.noise = (this.noise >> 1) | ((((this.noise >> 14) ^ this.noise) & 1) << 22);

			return (sum > short.MaxValue) ? short.MaxValue : (sum < short.MinValue) ? short.MinValue : sum;
		}

		private int CalculateDrums(int index)
		{
			int hiHat = this.channels[7].Modulator.Phase >> 9;
			int cymbal = this.channels[8].Carrier.Phase >> 9;
			int bit = (((hiHat >> 2) ^ (hiHat >> 7)) | ((hiHat >> 3) ^ (cymbal >> 5)) | ((cymbal >> 3) ^ (cymbal >> 5))) & 1;
			int noiseBit = this.noise & 1;
			Channel channel = this.channels[index];

			if (index == 7)
			{
				int hiHatPhase = (bit << 9) | ((bit ^ noiseBit) != 0 ? 0xd0 : 0x34);
				int snarePhase = (hiHat & 0x100) != 0 ? 0x200 : 0x100;
				return Calculate(channel.Modulator, hiHatPhase) + Calculate(channel.Carrier, snarePhase ^ (noiseBit << 8));
			}

			return Calculate(channel.Modulator, channel.Modulator.Phase >> 9) + Calculate(channel.Carrier, (bit << 9) | 0x100);
		}
	}
}
