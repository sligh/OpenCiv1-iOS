using OpenCiv1.Editor;
using System.Text.Json;

namespace OpenCiv1.Multiplayer
{
	/// <summary>
	/// The messages of an online game on this device
	/// </summary>
	public class MultiplayerChat
	{
		private const int MaximumCount = 300;

		private string path = "";

		/// <summary>Never changed, only replaced, so the screen can use it while new messages arrive</summary>
		public List<OnlineMessage> Messages { get; set; } = new();
		/// <summary>The last message the player has seen</summary>
		public int Read { get; set; }
		/// <summary>The last message with a notification</summary>
		public int Notified { get; set; }

		public int LastID => this.Messages.LastOrDefault()?.Id ?? 0;

		public static MultiplayerChat Load(string path)
		{
			MultiplayerChat? chat = null;

			try
			{
				chat = File.Exists(path) ? JsonSerializer.Deserialize<MultiplayerChat>(File.ReadAllText(path)) : null;
			}
			catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
			{
				Console.WriteLine($"{path}: {e.Message}");
			}

			chat ??= new();
			chat.path = path;

			return chat;
		}

		/// <summary>
		/// The same message can arrive twice, with the answer to an own one and with the regular request
		/// </summary>
		public void Add(IEnumerable<OnlineMessage> messages) => Change(chat =>
			chat.Messages = chat.Messages.Concat(messages).DistinctBy(message => message.Id).OrderBy(message => message.Id).TakeLast(MaximumCount).ToList());

		public void Change(Action<MultiplayerChat> change)
		{
			lock (this)
			{
				(List<OnlineMessage>, int, int) before = (this.Messages, this.Read, this.Notified);

				change(this);

				// The game could have been removed in the meantime
				if (before != (this.Messages, this.Read, this.Notified) && Directory.Exists(Path.GetDirectoryName(this.path)))
				{
					EditorFiles.Replace(this.path, path => File.WriteAllText(path, JsonSerializer.Serialize(this)));
				}
			}
		}
	}
}
