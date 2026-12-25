namespace OpenCiv1.Audio
{
	/// <summary>
	/// Runs ASOUND.CVL, the AdLib driver from the original game files, which contains all tunes and sound effects.
	/// The file has a table with six functions. The original game calls the worker with the refresh rate of the screen (70 Hz)
	/// and the fast worker four times as often.
	/// </summary>
	public class SoundDriver
	{
		public const string FileName = "ASOUND.CVL";
		public const int WorkerRate = 70;
		public const int MaximumTune = 0x2c;

		private const int FastWorkerCount = 4;
		private const double CapacitorFactor = 0.9994;
		private const int LoadSegment = 0x1000;
		private const int StackSegment = 0x5000;

		private enum Function { Initialize, PlayTune, Close, Worker, FastWorker, Timer }

		private readonly Cpu8086 cpu = new();
		private readonly int[] functions = new int[6];
		private int register = 0;
		private byte timerStatus = 0;
		private int sampleCounter = 0;
		private int fastCounter = 0;
		private int previousSample = 0;
		private double output = 0;

		public AdLibChip Chip { get; } = new();

		/// <summary>Called for each value written to the sound chip, for tests</summary>
		public Action<int, byte>? RegisterWritten = null;

		/// <summary>Number of calls of the worker since the current tune was started</summary>
		public int Position { get; private set; } = 0;

		public SoundDriver(byte[] file)
		{
			int Word(int offset) => file[offset] | (file[offset + 1] << 8);

			if (file.Length < 0x240 || Word(0) != 0x5a4d)
				throw new InvalidDataException($"{FileName} is not a sound driver");

			int header = Word(8) * 16;
			int length = Math.Min(file.Length, (Word(4) * 512) - (Word(2) == 0 ? 0 : 512 - Word(2))) - header;

			if (length < 0x40 || length > (StackSegment - LoadSegment) * 16)
				throw new InvalidDataException($"{FileName} is damaged");

			Array.Copy(file, header, this.cpu.Memory, LoadSegment * 16, length);

			for (int i = 0; i < Word(6); i++)
			{
				int entry = Word(0x18) + (i * 4);
				int address = ((LoadSegment + Word(entry + 2)) * 16) + Word(entry);
				int value = (this.cpu.Memory[address] | (this.cpu.Memory[address + 1] << 8)) + LoadSegment;
				this.cpu.Memory[address] = (byte)value;
				this.cpu.Memory[address + 1] = (byte)(value >> 8);
			}

			for (int i = 0; i < this.functions.Length; i++)
			{
				this.functions[i] = Word(header + 0x32 + (i * 2));
			}

			this.cpu.ReadPort = ReadPort;
			this.cpu.WritePort = WritePort;

			if (Call(Function.Initialize, 0) != 0)
				throw new InvalidDataException("The sound driver doesn't find the sound chip");
		}

		private ushort Call(Function function, params ushort[] parameters) =>
			this.cpu.CallFar(LoadSegment, this.functions[(int)function], StackSegment, 0xfff0, parameters);

		private byte ReadPort(int port) => (port == 0x388) ? this.timerStatus : (byte)0xff;

		private void WritePort(int port, byte value)
		{
			if (port == 0x388)
			{
				this.register = value;
			}
			else if (port == 0x389)
			{
				if (this.register == 4)
				{
					// The driver detects the chip by starting a timer, which is over immediately
					this.timerStatus = (value & 0x80) != 0 ? (byte)0 : (value & 1) != 0 && (value & 0x40) == 0 ? (byte)0xc0 : this.timerStatus;
				}

				this.Chip.Write(this.register, value);
				this.RegisterWritten?.Invoke(this.register, value);
			}
		}

		public void PlayTune(int tune)
		{
			if (tune >= 0 && tune <= MaximumTune)
			{
				Call(Function.PlayTune, (ushort)tune);
				this.Position = 0;
			}
		}

		/// <summary>
		/// Calculates the next samples with the rate of the sound chip
		/// </summary>
		public void Render(Span<short> samples)
		{
			for (int i = 0; i < samples.Length; i++)
			{
				this.sampleCounter += WorkerRate * FastWorkerCount;

				if (this.sampleCounter >= AdLibChip.Rate)
				{
					this.sampleCounter -= AdLibChip.Rate;

					if (++this.fastCounter == FastWorkerCount)
					{
						this.fastCounter = 0;
						this.Position++;
						Call(Function.Worker);
					}

					Call(Function.FastWorker);
				}

				// The output of the card has a capacitor, without it a stopped note leaves a constant level and clicks
				int sample = this.Chip.NextSample();
				this.output = sample - this.previousSample + (this.output * CapacitorFactor);
				this.previousSample = sample;
				samples[i] = (this.output > short.MaxValue) ? short.MaxValue : (this.output < short.MinValue) ? short.MinValue : (short)this.output;
			}
		}
	}
}
