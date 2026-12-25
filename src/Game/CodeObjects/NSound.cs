using OpenCiv1.Audio;

namespace OpenCiv1
{
	public class NSound
	{
		private OpenCiv1Game parent;
		private int bufferPosition = 0;

		/// <summary>
		/// Plays the sound, null if the platform doesn't support it or the original driver is missing
		/// </summary>
		public static SoundPlayer? Player { get; set; } = null;

		/// <summary>
		/// A tune can be heard, and <see cref="SoundTimer"/> is its position
		/// </summary>
		public bool Active => Player is SoundPlayer player && player.Enabled && player.Active;

		/// <summary>
		/// The setting of the user is more important than the one in a saved game
		/// </summary>
		public void ApplySetting()
		{
			if (Player != null)
			{
				this.parent.GameData.GameSettingFlags.Sound = Player.Enabled;
			}
		}

		/// <summary>
		/// The user changed the sound option of the game
		/// </summary>
		public void SettingChanged()
		{
			if (Player != null)
			{
				Player.Enabled = this.parent.GameData.GameSettingFlags.Sound;
			}
		}

		public NSound(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Initializes the sound engine
		/// </summary>
		/// <returns></returns>
		public int InitSoundEngine()
		{
			bufferPosition = 0;

			return 0;
		}

		/// <summary>
		/// Used for a sound decoding
		/// </summary>
		/// <returns></returns>
		public int SoundWorker()
		{
			bufferPosition++;
			
			return 0;
		}

		/// <summary>
		/// Used for a fast sound decoding
		/// </summary>
		public void FastSoundWorker()
		{
		}

		/// <summary>
		/// Gets the sound buffer position
		/// </summary>
		/// <returns></returns>
		public int SoundTimer()
		{
			return this.Active ? Player!.Position : bufferPosition;
		}

		/// <summary>
		/// Plays the tune
		/// </summary>
		/// <param name="tune"></param>
		/// <param name="param2"></param>
		public void PlayTune(short tune, ushort param2)
		{
			Player?.PlayTune(tune);
			bufferPosition = 0;
		}

		/// <summary>
		/// Closes the sound engine
		/// </summary>
		/// <returns></returns>
		public int CloseSoundEngine()
		{
			Player?.Stop();

			return 0;
		}
	}
}
