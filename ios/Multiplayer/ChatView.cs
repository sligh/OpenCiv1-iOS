using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv1.Multiplayer;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The messages between the players of an online game, on the page of the game and over the running game.
	/// The input and the newest messages are at the top, because the on-screen keyboard covers the lower part
	/// </summary>
	public class ChatView : StackPanel
	{
		private const int MaximumShown = 100;

		private readonly MultiplayerEntry entry;
		private readonly StackPanel inputArea = new() { Spacing = 6 };
		private readonly TextBlock status = EditorUi.Text("");
		private readonly StackPanel list = new() { Spacing = 6 };
		private readonly TextBox input;
		private readonly Button sendButton;

		private int receiver = 0;
		private bool sending = false;
		private string submission = "";
		private string shownPlayers = "-";
		private List<OnlineMessage>? shownMessages = null;

		public ChatView(MultiplayerEntry entry)
		{
			this.entry = entry;
			this.Spacing = 8;

			this.input = new TextBox { MaxLength = OnlineClient.MaximumMessageLength, FontSize = 16, MinHeight = 44, MaxHeight = 120, TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Center, PlaceholderText = "Write a message" };
			AutomationProperties.SetName(this.input, "Message");
			// Another text is another message
			this.input.TextChanged += (_, _) => { if (!this.sending) { this.submission = ""; } };
			this.input.KeyDown += (_, e) =>
			{
				if (e.Key == Key.Enter)
				{
					e.Handled = true;
					Send();
				}
			};
			this.sendButton = EditorUi.Button("Send", Send, EditorUi.AccentBrush);
			DockPanel.SetDock(this.sendButton, Dock.Right);

			this.status.IsVisible = false;
			this.Children.AddRange(new Control[] { this.inputArea, new DockPanel { Children = { this.sendButton, this.input } }, this.status, this.list,
				EditorUi.Text("Messages are stored on the game server until the game is deleted. Anyone with access to the server could read them.") });
			UpdateMessages();
		}

		/// <summary>
		/// Shows new messages, and marks them as read. What was typed stays
		/// </summary>
		public void UpdateMessages()
		{
			OnlinePlayer[] others = this.entry.State?.Others.OrderBy(player => player.Id).ToArray() ?? Array.Empty<OnlinePlayer>();
			string players = string.Join("|", others.Select(player => $"{player.Id} {player.Name}"));

			if (players != this.shownPlayers)
			{
				this.shownPlayers = players;
				this.inputArea.Children.Clear();

				if (others.All(player => player.Id != this.receiver))
				{
					this.receiver = 0;
				}

				if (others.Length > 1)
				{
					this.inputArea.Children.Add(EditorUi.Select("To", others.Select(player => (player.Id, $"Only {player.Name}")).Prepend((0, "Everybody")).ToList(), this.receiver, id => this.receiver = id));
				}
				else
				{
					this.inputArea.Children.Add(EditorUi.Text((others.Length == 1) ? $"To {others[0].Name}, who gets it at once in the game, or at the next visit." : "There is nobody to write to at the moment."));
				}

				this.input.IsEnabled = this.sendButton.IsEnabled = others.Length > 0;
			}

			List<OnlineMessage> messages = this.entry.Chat.Messages;

			if (messages == this.shownMessages)
				return;

			this.shownMessages = messages;
			this.entry.MarkMessagesRead();
			this.list.Children.Clear();

			foreach (OnlineMessage message in messages.AsEnumerable().Reverse().Take(MaximumShown))
			{
				this.list.Children.Add(CreateMessage(message));
			}

			if (messages.Count == 0)
			{
				this.list.Children.Add(EditorUi.Text("No messages yet."));
			}
		}

		private Control CreateMessage(OnlineMessage message)
		{
			bool own = message.From == this.entry.PlayerID;
			string receiver = (message.To == 0) ? "" : own ? $" to {this.entry.State?.Players.Find(player => player.Id == message.To)?.Name}, private" : ", only to you";
			DateTime time = DateTimeOffset.FromUnixTimeSeconds(message.Time).LocalDateTime;

			return new Border
			{
				Background = own ? EditorUi.AccentBrush : EditorUi.ItemBrush,
				CornerRadius = new Avalonia.CornerRadius(10),
				Padding = new Avalonia.Thickness(12, 7),
				Margin = own ? new Avalonia.Thickness(48, 0, 0, 0) : new Avalonia.Thickness(0, 0, 48, 0),
				HorizontalAlignment = own ? HorizontalAlignment.Right : HorizontalAlignment.Left,
				Child = new StackPanel
				{
					Children =
					{
						new TextBlock { Text = $"{(own ? "You" : message.Name)}{receiver} · {time.ToString((time.Date == DateTime.Today) ? "HH:mm" : "MMM d, HH:mm")}", FontSize = 12, Foreground = EditorUi.SecondaryTextBrush, TextWrapping = TextWrapping.Wrap },
						new TextBlock { Text = message.Text, FontSize = 16, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap }
					}
				}
			};
		}

		private void ShowStatus(string text)
		{
			this.status.Text = text;
			this.status.IsVisible = text.Length > 0;
		}

		private async void Send()
		{
			string text = (this.input.Text ?? "").Trim();

			if (this.sending || text.Length == 0 || !this.sendButton.IsEnabled)
				return;

			this.sending = true;
			this.input.IsReadOnly = true;
			this.submission = (this.submission.Length > 0) ? this.submission : Guid.NewGuid().ToString("N");
			ShowStatus("Sending...");

			try
			{
				await this.entry.SendMessageAsync(this.receiver, text, this.submission);
				this.input.Text = "";
				this.submission = "";
				ShowStatus("");
			}
			catch (Exception e) when (e is OnlineException or IOException)
			{
				ShowStatus($"Not sent: {e.Message}");
			}
			finally
			{
				this.sending = false;
				this.input.IsReadOnly = false;
			}

			UpdateMessages();
		}
	}
}
