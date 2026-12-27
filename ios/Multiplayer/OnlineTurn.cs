using Avalonia.Threading;
using OpenCiv1.Multiplayer;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Keeps an open online game up to date: sends the finished turn, asks the server whose turn it is
	/// and who is there, and gets the next turn. The game stays on the screen all the time
	/// </summary>
	public class OnlineTurn
	{
		private static readonly TimeSpan pollTime = TimeSpan.FromSeconds(5);
		// While somebody plays at the moment, to see the moves
		private static readonly TimeSpan livePollTime = TimeSpan.FromSeconds(3);
		private const int MaximumMovesPerRequest = 100;
		// While the own turn is played, or when nothing has happened for some minutes
		private static readonly TimeSpan slowPollTime = TimeSpan.FromSeconds(30);
		// Messages of somebody who is there should arrive soon, also when nothing else happens
		private static readonly TimeSpan idlePollTime = TimeSpan.FromSeconds(10);
		private static readonly TimeSpan fastPollDuration = TimeSpan.FromMinutes(3);
		// Somebody who was seen in this time is still there
		private const int PresentSeconds = 75;

		private readonly MultiplayerSession session;
		private readonly MultiplayerEntry entry;
		private readonly Func<bool> isWaiting;
		private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

		private DateTime nextPoll = DateTime.MinValue;
		private DateTime lastPoll = DateTime.MinValue;
		private DateTime lastChange = DateTime.UtcNow;
		private bool polling = false;
		private bool wasWaiting = false;
		private int lastRevision = -1;
		private string error = "";
		private MultiplayerSession? next = null;
		// The world on the screen of somebody who watches
		private int watchedVersion = 0;

		// The version whose moves are received, and how much of them
		private int liveVersion = 0;
		private int liveLength = 0;
		private DateTime nextSend = DateTime.MinValue;
		// Older servers can't do it, then there is only the playback
		private bool canSend = true;

		/// <param name="isWaiting">The turn of the player is over, the engine shows the map for looking around</param>
		public OnlineTurn(MultiplayerSession session, Func<bool> isWaiting)
		{
			this.session = session;
			this.entry = session.Entry!;
			this.isWaiting = isWaiting;
			this.watchedVersion = this.entry.State?.Version ?? 0;
			this.timer.Tick += (_, _) => Tick();
			this.timer.Start();
		}

		/// <summary>The text of the bar</summary>
		public string Text { get; private set; } = "";

		/// <summary>The player can begin the turn, or see the result</summary>
		public bool Ready => this.next != null && this.isWaiting();

		public bool Finished => this.entry.State?.Finished ?? false;

		public MultiplayerEntry Entry => this.entry;

		/// <summary>The messages are on the screen</summary>
		public bool ChatOpen { get; set; }

		/// <summary>Older servers have no messages</summary>
		public bool CanChat => !this.entry.Gone && this.entry.State is { Chat: not null } state && (state.Others.Any() || this.entry.Chat.Messages.Count > 0);

		public void Begin()
		{
			if (this.Ready)
			{
				this.session.Next = this.next;
				this.next = null;
			}
		}

		/// <summary>The player does something, so the news should arrive quickly</summary>
		public void Touched()
		{
			this.lastChange = DateTime.UtcNow;
			Interlocked.Exchange(ref this.session.LastTouch, Environment.TickCount64);
		}

		public void Suspend() => this.timer.Stop();

		public void Resume()
		{
			this.nextPoll = DateTime.MinValue;
			this.lastChange = DateTime.UtcNow;
			this.timer.Start();
		}

		private void Tick()
		{
			bool waiting = this.isWaiting();

			if (waiting != this.wasWaiting)
			{
				this.wasWaiting = waiting;
				this.lastChange = DateTime.UtcNow;
				this.nextPoll = DateTime.MinValue;
			}

			this.Text = Describe(waiting);

			if (this.polling || this.entry.Gone)
				return;

			if (DateTime.UtcNow >= this.nextPoll || (this.ChatOpen && DateTime.UtcNow >= this.lastPoll + livePollTime))
			{
				Poll(waiting);
			}
			else if (!waiting && !this.session.OutgoingMoves.IsEmpty && DateTime.UtcNow >= this.nextSend)
			{
				Send();
			}
		}

		private async void Send()
		{
			this.polling = true;

			try
			{
				await SendMoves();
			}
			finally
			{
				this.polling = false;
			}
		}

		/// <summary>
		/// The moves are also in the finished turn, so it doesn't matter if some of them get lost here
		/// </summary>
		private async Task SendMoves()
		{
			this.nextSend = DateTime.UtcNow + livePollTime;

			while (!this.session.OutgoingMoves.IsEmpty)
			{
				List<(int, MultiplayerMove)> moves = new();

				while (moves.Count < MaximumMovesPerRequest && this.session.OutgoingMoves.TryDequeue(out (int, MultiplayerMove) move))
				{
					moves.Add(move);
				}

				if (!this.canSend)
					continue;

				try
				{
					await this.entry.SendMovesAsync(LiveMoves.Write(moves));
				}
				catch (OnlineException e)
				{
					this.canSend = e.Type != "action";
				}
			}
		}

		/// <summary>
		/// Gets the moves of the others since the last time, also the end of a turn that is over in the meantime
		/// </summary>
		private async Task ReceiveMoves(OnlineState state)
		{
			if (this.liveVersion == 0)
			{
				this.liveVersion = this.entry.IsWatching ? this.watchedVersion : state.Version;
				this.liveLength = 0;
			}

			while (this.liveVersion <= (this.entry.IsWatching ? this.watchedVersion : state.Version))
			{
				bool complete = this.liveVersion < state.Version;

				if (complete || state.Moves > this.liveLength)
				{
					byte[] data = await this.entry.GetMovesAsync(this.liveVersion, this.liveLength);

					this.liveLength += data.Length;

					foreach (MultiplayerMove move in LiveMoves.Read(data, this.entry.PlayerID))
					{
						this.session.IncomingMoves.Enqueue(move);
						this.lastChange = DateTime.UtcNow;
					}
				}

				if (!complete)
					break;

				this.liveVersion++;
				this.liveLength = 0;
			}
		}

		private async void Poll(bool waiting)
		{
			this.polling = true;

			try
			{
				// The last moves of the finished turn, before the server gives it to the next player
				if (waiting && this.entry.HasOutbox)
				{
					await SendMoves();
				}

				OnlineState state = await this.entry.RefreshAsync(waiting ? "open" : "playing");

				this.error = "";

				if (state.Revision != this.lastRevision)
				{
					this.lastRevision = state.Revision;
					this.lastChange = DateTime.UtcNow;
				}

				if (!waiting)
				{
					this.liveVersion = 0;
				}
				else if (state.Moves > 0 || (this.liveVersion != 0 && this.liveVersion < state.Version) || this.liveVersion == 0)
				{
					try
					{
						await ReceiveMoves(state);
					}
					catch (Exception e) when (e is OnlineException { Temporary: false } or InvalidDataException or EndOfStreamException)
					{
						// The playback at the beginning of the turn shows everything
						this.liveVersion = state.Version;
						this.liveLength = state.Moves;
					}
				}

				// Somebody who watches gets each new world without asking, after the last moves of the old one
				if (this.entry.IsWatching && waiting && this.isWaiting() && !state.Finished && this.session.Next == null && state.Version != this.watchedVersion && this.session.IncomingMoves.IsEmpty)
				{
					this.session.Next = await this.entry.CreateLookSessionAsync();
					this.watchedVersion = this.liveVersion = state.Version;
					this.liveLength = 0;
				}

				// The engine still has the old turn until it waits
				if (waiting && this.isWaiting() && this.next == null && this.session.Next == null && !this.entry.HasOutbox && (state.YourTurn || state.Finished))
				{
					this.next = await this.entry.CreateTurnSessionAsync();
					this.session.TurnReady = true;
				}
			}
			catch (OnlineException e)
			{
				this.error = e.Temporary ? "No connection to the game server" : e.Message;
			}
			catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
			{
				this.error = e.Message;
			}
			finally
			{
				this.polling = false;
				this.lastPoll = DateTime.UtcNow;
				this.nextPoll = this.lastPoll + GetPollTime(waiting);
				this.Text = Describe(this.isWaiting());
			}
		}

		private TimeSpan GetPollTime(bool waiting)
		{
			OnlineState? state = this.entry.State;
			bool present = state != null && state.Others.Any(player => IsPresent(player, state.Now));

			if (!waiting || this.next != null || DateTime.UtcNow - this.lastChange > fastPollDuration)
				return present ? idlePollTime : slowPollTime;

			return (state?.Actor is { You: false, Activity: "playing" } actor && IsPresent(actor, state.Now)) ? livePollTime : pollTime;
		}

		private string Describe(bool waiting)
		{
			OnlineState? state = this.entry.State;

			if (state == null)
				return "";

			if (this.entry.Gone)
				return "This game was deleted for everybody";

			string turn = $"turn {state.Turn + 1}";

			if (!waiting)
			{
				string others = string.Join(", ", state.Others.Select(player => DescribePresence(player, state.Now)).Where(text => text.Length > 0));

				return $"Your turn, {turn}" + ((this.error.Length > 0) ? $" · {this.error}" : (others.Length > 0) ? $" · {others}" : "");
			}

			if (this.entry.HasOutbox)
				return (this.error.Length > 0) ? $"{this.error}. Your turn is safe and is sent later" : "Your turn is being sent...";

			if (this.error.Length > 0)
				return this.error;

			if (state.Finished)
				return "The game is finished";

			if (this.entry.IsWatching)
				return $"Watching {state.Players.Find(player => player.Id == this.entry.PlayerID)?.Name} · {state.Actor?.Name}'s turn, {turn}";

			if (state.You is not { Left: false })
				return "The computer plays for you now";

			if (state.YourTurn)
				return (this.next != null) ? "It's your turn!" : "Getting your turn...";

			OnlinePlayer? actor = state.Actor;
			string presence = (actor == null) ? "" : DescribePresence(actor, state.Now);

			return $"{actor?.Name}'s turn, {turn}" + ((presence.Length > 0) ? $" · {presence}" : "");
		}

		public static bool IsPresent(OnlinePlayer player, long time) => player.Seen > 0 && time - player.Seen <= PresentSeconds;

		/// <summary>
		/// Empty if the server doesn't know it
		/// </summary>
		public static string DescribePresence(OnlinePlayer player, long time)
		{
			if (player.Seen <= 0)
				return "";

			long seconds = Math.Max(0, time - player.Seen);

			if (seconds <= PresentSeconds)
				return (player.Activity == "playing" && player.Actor) ? $"{player.Name} is playing now" : (player.Activity == "online") ? $"{player.Name} is online" : $"{player.Name} is here";

			(long count, string unit) = (seconds < 3600) ? (Math.Max(1, seconds / 60), "minute") : (seconds < 86400) ? (seconds / 3600, "hour") : (seconds / 86400, "day");

			return $"{player.Name} was here {count} {unit}{((count == 1) ? "" : "s")} ago";
		}
	}
}
