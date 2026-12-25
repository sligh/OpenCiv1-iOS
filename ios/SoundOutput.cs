using AudioToolbox;
using AVFoundation;
using Foundation;
using OpenCiv1.Audio;
using System.Runtime.InteropServices;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Plays the sound of the game with the original AdLib driver from the game files
	/// </summary>
	public static class SoundOutput
	{
		private const string SettingName = "SoundOff";
		private const int BufferCount = 4;
		private const int BufferSamples = 1024;

		private static readonly object queueLock = new();
		private static OutputAudioQueue? queue = null;
		private static SoundPlayer? player = null;
		private static NSObject? interruptionObserver = null;
		private static bool wanted = false;

		/// <summary>
		/// Setting of the app, also changed by the sound option in the game
		/// </summary>
		public static bool Enabled
		{
			get => !NSUserDefaults.StandardUserDefaults.BoolForKey(SettingName);
			set => NSUserDefaults.StandardUserDefaults.SetBool(!value, SettingName);
		}

		/// <summary>
		/// Prepares the sound for a new game. The game also works without it.
		/// </summary>
		public static void StartGame()
		{
			player = null;

			try
			{
				string path = OpenCiv1Game.ResourcePath + SoundDriver.FileName;

				if (File.Exists(path))
				{
					player = new SoundPlayer(File.ReadAllBytes(path), Enabled);
					player.EnabledChanged += value => Enabled = value;
				}
			}
			catch (Exception e)
			{
				Console.WriteLine($"No sound: {e.Message}");
			}

			NSound.Player = player;
			Resume();
		}

		public static void EndGame()
		{
			Pause();
			NSound.Player = null;
			player = null;
		}

		public static unsafe void Resume()
		{
			lock (queueLock)
			{
				if (player == null || queue != null)
					return;

				wanted = true;

				try
				{
					AVAudioSession session = AVAudioSession.SharedInstance();
					// Respects the mute switch, and other apps can continue to play music
					session.SetCategory(AVAudioSessionCategory.Ambient);
					session.SetActive(true);

					interruptionObserver ??= AVAudioSession.Notifications.ObserveInterruption((_, e) =>
					{
						if (e.InterruptionType == AVAudioSessionInterruptionType.Began)
						{
							StopQueue();
						}
						else if (wanted)
						{
							Resume();
						}
					});

					AudioStreamBasicDescription format = AudioStreamBasicDescription.CreateLinearPCM(AdLibChip.Rate, 1, 16, false);
					OutputAudioQueue newQueue = new(format);
					newQueue.BufferCompleted += (sender, e) => FillBuffer((OutputAudioQueue)sender!, e.UnsafeBuffer);
					queue = newQueue;

					for (int i = 0; i < BufferCount; i++)
					{
						if (newQueue.AllocateBuffer(BufferSamples * sizeof(short), out AudioQueueBuffer* buffer) == AudioQueueStatus.Ok)
						{
							FillBuffer(newQueue, buffer);
						}
					}

					AudioQueueStatus status = newQueue.Start();

					if (status != AudioQueueStatus.Ok)
					{
						Console.WriteLine($"The sound doesn't start: {status}");
						StopQueue();
					}
				}
				catch (Exception e)
				{
					Console.WriteLine($"No sound: {e.Message}");
					StopQueue();
				}
			}
		}

		public static void Pause()
		{
			wanted = false;
			StopQueue();
		}

		private static void StopQueue()
		{
			OutputAudioQueue? oldQueue;

			lock (queueLock)
			{
				oldQueue = queue;
				queue = null;
			}

			// Outside of the lock, this waits for the callback
			oldQueue?.Stop(true);
			oldQueue?.Dispose();
		}

		private static unsafe void FillBuffer(OutputAudioQueue target, AudioQueueBuffer* buffer)
		{
			// The queue was stopped
			if (target != queue)
				return;

			Span<short> samples = new((void*)buffer->AudioData, BufferSamples);

			if (player is SoundPlayer current)
			{
				current.Render(samples);
			}
			else
			{
				samples.Clear();
			}

			buffer->AudioDataByteSize = BufferSamples * sizeof(short);
			target.EnqueueBuffer(buffer, []);
		}

#if DEBUG
		/// <summary>
		/// Measures the speed of the sound, set the environment variable OPENCIV1_SOUND_TEST
		/// </summary>
		public static void Test()
		{
			if (Environment.GetEnvironmentVariable("OPENCIV1_SOUND_TEST") == null)
				return;

			new Thread(() =>
			{
				SoundPlayer test = new(File.ReadAllBytes(OpenCiv1Game.ResourcePath + SoundDriver.FileName), true);
				short[] samples = new short[BufferSamples];

				foreach (int tune in new[] { 3, 12, 34 })
				{
					test.PlayTune(tune);
					System.Diagnostics.Stopwatch time = System.Diagnostics.Stopwatch.StartNew();
					double slowest = 0;
					int blocks = 5 * AdLibChip.Rate / BufferSamples;

					for (int i = 0; i < blocks; i++)
					{
						double start = time.Elapsed.TotalMilliseconds;
						test.Render(samples);
						slowest = Math.Max(slowest, time.Elapsed.TotalMilliseconds - start);
					}

					Console.WriteLine($"SOUNDTEST tune {tune}: {time.Elapsed.TotalMilliseconds / blocks:0.00} ms for {BufferSamples * 1000.0 / AdLibChip.Rate:0.0} ms of sound, slowest {slowest:0.0} ms");
				}
			}).Start();
		}
#endif
	}
}
