using System.Diagnostics;
using OpenCiv1.Audio;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// Plays all tunes and effects with the original driver, see ../README.md
	/// </summary>
	public static class Program
	{
		public static int Main(string[] args)
		{
			if (args.Length < 1)
			{
				Console.WriteLine("SoundTests <original game files> [folder for WAV files] [seconds] [tune ...]");
				return 2;
			}

			byte[] file = File.ReadAllBytes(Path.Combine(args[0], SoundDriver.FileName));
			string? folder = args.Length > 1 ? args[1] : null;
			int seconds = args.Length > 2 ? int.Parse(args[2]) : 20;
			int[] tunes = args.Length > 3 ? args.Skip(3).Select(int.Parse).ToArray() : Enumerable.Range(0, SoundDriver.MaximumTune + 1).ToArray();
			int failed = 0;

			Parallel.ForEach(tunes, tune =>
			{
				string result;

				try
				{
					result = "ok     " + Play(file, tune, seconds, folder);
				}
				catch (Exception e)
				{
					Interlocked.Increment(ref failed);
					result = "FAILED " + e;
				}

				lock (file)
				{
					Console.WriteLine($"  tune {tune,2}: {result}");
				}
			});

			// The tunes 0 and 1 end the music
			for (int stop = 0; stop < 2; stop++)
			{
				SoundDriver driver = new(file);
				short[] samples = new short[AdLibChip.Rate * 2];
				driver.PlayTune(12);
				driver.Render(samples);
				driver.PlayTune(stop);
				driver.Render(samples);
				int rest = samples.Skip(AdLibChip.Rate).Max(sample => Math.Abs((int)sample));
				Console.WriteLine($"  stop {stop}: {(rest < 16 ? "ok" : "FAILED")}, level after one second {rest}");
				failed += rest < 16 ? 0 : 1;
			}

			Console.WriteLine($"{tunes.Length + 2 - failed} passed, {failed} failed");

			return failed == 0 ? 0 : 1;
		}

		private static string Play(byte[] file, int tune, int seconds, string? folder)
		{
			SoundDriver driver = new(file);
			short[] samples = new short[seconds * AdLibChip.Rate];
			int notes = 0;
			List<string> melody = new();
			bool rhythm = false;
			bool[] keys = new bool[9];

			driver.RegisterWritten = (register, value) =>
			{
				if (register is >= 0xb0 and < 0xb9)
				{
					bool on = (value & 0x20) != 0;
					if (on && !keys[register & 15])
					{
						notes++;

						if (Environment.GetEnvironmentVariable("NOTES") != null)
						{
							int frequency = driver.Chip.GetRegister(register - 0x10) | ((value & 3) << 8);
							double hertz = frequency * AdLibChip.Rate / Math.Pow(2, 20 - ((value >> 2) & 7)) * new[] { 0.5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 12, 12, 15, 15 }[driver.Chip.GetRegister(0x23 + ((register & 15) / 3 * 8) + ((register & 15) % 3)) & 15];
							int note = (int)Math.Round(69 + (12 * Math.Log2(Math.Max(1, hertz) / 440)));
							melody.Add($"{driver.Position}/{register & 15}:{new[] { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" }[((note % 12) + 12) % 12]}{(note / 12) - 1}");
						}
					}
					keys[register & 15] = on;
				}

				rhythm |= register == 0xbd && (value & 0x20) != 0;
			};

			Stopwatch time = Stopwatch.StartNew();
			driver.PlayTune(tune);
			driver.Render(samples);

			int peak = samples.Max(sample => Math.Abs((int)sample));
			int last = Array.FindLastIndex(samples, sample => Math.Abs((int)sample) > 16);

			if (tune > 2 && peak < 100)
				throw new Exception($"Nothing to hear, {notes} notes");

			if (folder != null)
			{
				Directory.CreateDirectory(folder);
				WriteWave(Path.Combine(folder, $"tune {tune:00}.wav"), samples);
			}

			return $"{notes,4} notes, peak {peak,5}, sound until {last / (double)AdLibChip.Rate,5:0.0} s{(rhythm ? ", drums" : "")}, {seconds * 1000 / Math.Max(1, time.ElapsedMilliseconds)} times faster than real time{(melody.Count > 0 ? "\n" + string.Join(" ", melody) : "")}";
		}

		private static void WriteWave(string path, short[] samples)
		{
			using BinaryWriter writer = new(File.Create(path));
			writer.Write("RIFF"u8);
			writer.Write(36 + (samples.Length * 2));
			writer.Write("WAVEfmt "u8);
			writer.Write(16);
			writer.Write((short)1);
			writer.Write((short)1);
			writer.Write(AdLibChip.Rate);
			writer.Write(AdLibChip.Rate * 2);
			writer.Write((short)2);
			writer.Write((short)16);
			writer.Write("data"u8);
			writer.Write(samples.Length * 2);

			foreach (short sample in samples)
			{
				writer.Write(sample);
			}
		}
	}
}
