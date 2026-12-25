namespace OpenCiv1.Audio
{
	/// <summary>
	/// Connects the game, which starts the tunes, with the sound output of the platform, which asks for samples from its own thread
	/// </summary>
	public class SoundPlayer
	{
		private const int StopTune = 0;

		private readonly object driverLock = new();
		private readonly SoundDriver driver;
		private bool enabled;
		private int position = 0;
		private long lastRenderTime = long.MinValue / 2;

		/// <summary>Called when the user turns the sound on or off</summary>
		public event Action<bool>? EnabledChanged;

		/// <param name="file">Content of the original driver, ASOUND.CVL</param>
		public SoundPlayer(byte[] file, bool enabled)
		{
			this.driver = new SoundDriver(file);
			this.enabled = enabled;
		}

		public bool Enabled
		{
			get => this.enabled;
			set
			{
				if (this.enabled != value)
				{
					this.enabled = value;
					this.EnabledChanged?.Invoke(value);
				}

				if (!value)
				{
					Stop();
				}
			}
		}

		/// <summary>
		/// The output is working. It isn't while the app is in the background, or another app needs the sound.
		/// </summary>
		public bool Active => Environment.TickCount64 - Volatile.Read(ref this.lastRenderTime) < 400;

		/// <summary>Position in the current tune, in 1/70 seconds</summary>
		public int Position => Volatile.Read(ref this.position);

		public void PlayTune(int tune)
		{
			lock (this.driverLock)
			{
				this.driver.PlayTune(tune);
				Volatile.Write(ref this.position, 0);
			}
		}

		public void Stop() => PlayTune(StopTune);

		/// <summary>
		/// Calculates the next samples, 16 bit, mono, <see cref="AdLibChip.Rate"/> per second
		/// </summary>
		public void Render(Span<short> samples)
		{
			lock (this.driverLock)
			{
				this.driver.Render(samples);
				Volatile.Write(ref this.position, this.driver.Position);
			}

			Volatile.Write(ref this.lastRenderTime, Environment.TickCount64);
		}
	}
}
