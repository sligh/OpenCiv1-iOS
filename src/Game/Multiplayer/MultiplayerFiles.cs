using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Scenarios;
using System.Text.Json;

namespace OpenCiv1.Multiplayer
{
	/// <summary>
	/// A multiplayer game on this device, in an own folder. All files are replaced as a whole:
	/// entry.json   this class
	/// game.bin     the game, online only while it's the turn of this player
	/// look.bin     online: what the player saw at the end of the last turn
	/// outbox.bin   online: a finished turn the server doesn't have yet
	/// chat.json    online: the messages between the players
	/// </summary>
	public class MultiplayerEntry
	{
		public string Name { get; set; } = "";
		public string Code { get; set; } = "";
		public string Key { get; set; } = "";
		public string Address { get; set; } = "";
		/// <summary>The player on this device in an online game</summary>
		public int PlayerID { get; set; }
		/// <summary>The map of a new online game, only on the device that creates the world</summary>
		public string MapPath { get; set; } = "";
		/// <summary>The same for the rules, later they are a part of the game</summary>
		public GameRules Rules { get; set; } = new();
		/// <summary>The version of the server game.bin or outbox.bin was made from, 0 for a new world</summary>
		public int Version { get; set; }
		/// <summary>The players of the lobby the new world was created for</summary>
		public int Revision { get; set; }
		public string Submission { get; set; } = "";
		/// <summary>The outbox is the turn of somebody who took too long</summary>
		public bool Skipped { get; set; }
		/// <summary>The player has given up in the game, tell it to the server after the turn is sent</summary>
		public bool GaveUp { get; set; }
		/// <summary>The version with the last notification about the turn</summary>
		public int NotifiedVersion { get; set; }
		/// <summary>For the other players, as long as the game hasn't started</summary>
		public string Password { get; set; } = "";
		/// <summary>The server doesn't have the game any more. It isn't asked again, because it counts wrong codes</summary>
		public bool Gone { get; set; }
		/// <summary>The last answer of the server</summary>
		public OnlineState? State { get; set; }

		private string folder = "";

		public string Folder => this.folder;
		public bool IsOnline => this.Code.Length > 0;
		/// <summary>This device only watches, and sees the world of the player PlayerID</summary>
		public bool IsWatching => this.Key.StartsWith(OnlineClient.WatchPrefix, StringComparison.Ordinal);
		public string GamePath => Path.Combine(this.folder, "game.bin");
		public string LookPath => Path.Combine(this.folder, "look.bin");
		public string OutboxPath => Path.Combine(this.folder, "outbox.bin");
		private string ChatPath => Path.Combine(this.folder, "chat.json");
		private string EntryPath => Path.Combine(this.folder, "entry.json");

		public bool HasGame => File.Exists(this.GamePath);
		public bool HasLook => File.Exists(this.LookPath);
		public bool HasOutbox => File.Exists(this.OutboxPath);
		public DateTime Modified => new[] { this.GamePath, this.LookPath, this.OutboxPath, this.EntryPath }.Where(File.Exists).Select(File.GetLastWriteTime).DefaultIfEmpty().Max();

		#region Files
		public static string MainFolder => Path.Combine(OpenCiv1Game.MainPath, "Multiplayer");

		public static MultiplayerEntry Create(string name)
		{
			string path = Path.Combine(MainFolder, Guid.NewGuid().ToString("N")[..12]);
			Directory.CreateDirectory(path);

			return new MultiplayerEntry { folder = path, Name = name };
		}

		public static List<MultiplayerEntry> List()
		{
			List<MultiplayerEntry> entries = new();

			if (Directory.Exists(MainFolder))
			{
				foreach (string path in Directory.GetDirectories(MainFolder))
				{
					try
					{
						if (JsonSerializer.Deserialize<MultiplayerEntry>(File.ReadAllText(Path.Combine(path, "entry.json"))) is MultiplayerEntry entry)
						{
							entry.folder = path;
							entries.Add(entry);
						}
					}
					catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
					{
						Console.WriteLine($"{path}: {e.Message}");
					}
				}
			}

			return entries.OrderByDescending(entry => entry.Modified).ToList();
		}

		public void SaveEntry()
		{
			// The game thread, the screen and the background check can save at the same time
			lock (this)
			{
				if (Directory.Exists(this.folder))
				{
					EditorFiles.Replace(this.EntryPath, path => File.WriteAllText(path, JsonSerializer.Serialize(this)));
				}
			}
		}

		public void Delete()
		{
			lock (this)
			{
				for (int i = 0; Directory.Exists(this.folder); i++)
				{
					try
					{
						Directory.Delete(this.folder, true);
					}
					catch (IOException) when (i < 5)
					{
						// Something was still being written into it
						Thread.Sleep(20);
					}
				}
			}
		}

		private static void Write(string path, byte[] file) => EditorFiles.Replace(path, temporaryPath => File.WriteAllBytes(temporaryPath, file));

		public static MultiplayerInfo? ReadInfo(string path)
		{
			try
			{
				return File.Exists(path) ? MultiplayerState.ReadInfo(File.ReadAllBytes(path)) : null;
			}
			catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or FormatException)
			{
				return null;
			}
		}
		#endregion

		#region Games on this device
		public MultiplayerSession CreateLocalSession(MultiplayerSetup? setup)
		{
			return new MultiplayerSession
			{
				Setup = setup,
				File = (setup == null) ? File.ReadAllBytes(this.GamePath) : null,
				Save = (file, _, type) =>
				{
					// The next save follows immediately
					if (type != MultiplayerSaveType.LookBack)
					{
						Write(this.GamePath, file);
					}
				}
			};
		}
		#endregion

		#region Online games
		private OnlineClient Client => new(this.Address);

		public static async Task<MultiplayerEntry> CreateOnlineAsync(string address, MultiplayerSetup setup, string mapName, string mapPath, string password = "")
		{
			MultiplayerPlayerSetup player = setup.Players[0];
			(OnlineState state, string key) = await new OnlineClient(address).CreateAsync(setup.Name, setup.DifficultyLevel, setup.CivilizationCount, setup.Rules.AddTo(mapName), player.Name, player.NationalityID, password, setup.TurnHours).ConfigureAwait(false);

			return Add(address, state, key, mapPath, password, setup.Rules);
		}

		public static async Task<MultiplayerEntry> JoinAsync(string address, string code, string name, int nationalityID, string password = "")
		{
			(OnlineState state, string key) = await new OnlineClient(address).JoinAsync(code, name, nationalityID, password).ConfigureAwait(false);

			return Add(address, state, key, "", password, new());
		}

		/// <param name="text">The code of the game and the one for watching</param>
		public static async Task<MultiplayerEntry> WatchAsync(string address, string text)
		{
			if (!OnlineClient.SplitWatchCode(text, out string code, out string watch))
				throw new OnlineException("game", "This is not a code for watching.");

			string key = OnlineClient.WatchPrefix + watch;
			OnlineState state = OnlineClient.CheckGame(await new OnlineClient(address).GetStateAsync(code, key).ConfigureAwait(false));
			MultiplayerEntry entry = List().Find(entry => entry.Code == state.Code && entry.IsWatching) ?? Add(address, state, key, "", "", new());

			entry.Key = key;
			entry.Gone = false;
			entry.State = state;

			if (entry.PlayerID == 0)
			{
				entry.PlayerID = state.Players.OrderBy(player => player.Left).First().Id;
			}

			entry.SaveEntry();

			return entry;
		}

		private static MultiplayerEntry Add(string address, OnlineState state, string key, string mapPath, string password, GameRules rules)
		{
			MultiplayerEntry entry = Create(state.Name);

			entry.Address = address;
			entry.Code = state.Code;
			entry.Key = key;
			entry.MapPath = mapPath;
			entry.Rules = rules;
			entry.Password = password;
			entry.PlayerID = state.You?.Id ?? 0;
			entry.State = state;
			entry.SaveEntry();

			return entry;
		}

		/// <summary>
		/// Sends a finished turn if there is one, and asks the server for the state of the game
		/// </summary>
		public async Task<OnlineState> RefreshAsync(string activity = "")
		{
			try
			{
				OnlineState state = await UpdateAsync(activity).ConfigureAwait(false);

				if (this.Gone)
				{
					this.Gone = false;
					SaveEntry();
				}

				await ReceiveMessagesAsync(state).ConfigureAwait(false);

				return state;
			}
			catch (OnlineException e) when (e.Type is "game" or "key")
			{
				this.Gone = true;
				SaveEntry();
				throw;
			}
		}

		private async Task<OnlineState> UpdateAsync(string activity)
		{
			if (this.HasOutbox)
			{
				byte[] file = File.ReadAllBytes(this.OutboxPath);

				try
				{
					this.State = (this.Version == 0) ?
						await this.Client.StartAsync(this.Code, this.Key, this.Revision, this.Submission, file).ConfigureAwait(false) :
						await this.Client.SendTurnAsync(this.Code, this.Key, this.Version, this.Submission, file, this.Skipped).ConfigureAwait(false);
				}
				catch (OnlineException e) when (!e.Temporary)
				{
					// The server will never accept it: the game went on without this turn, or the players have changed
					File.Delete(this.OutboxPath);
					throw;
				}

				File.Delete(this.OutboxPath);
				SaveEntry();

				if (this.GaveUp)
				{
					await this.Client.LeaveAsync(this.Code, this.Key).ConfigureAwait(false);
				}
			}

			OnlineState state = await this.Client.GetStateAsync(this.Code, this.Key, activity).ConfigureAwait(false);

			// Answers can arrive in the wrong order
			if (this.State == null || state.Revision >= this.State.Revision)
			{
				this.State = state;
				SaveEntry();
			}

			return this.State;
		}

		#region Messages
		private MultiplayerChat? chat = null;

		/// <summary>The messages of this game, also without a connection</summary>
		public MultiplayerChat Chat => this.chat ??= MultiplayerChat.Load(this.ChatPath);

		public IEnumerable<OnlineMessage> UnreadMessages => this.Chat.Messages.Where(message => message.From != this.PlayerID && message.Id > this.Chat.Read);

		public void MarkMessagesRead() => this.Chat.Change(chat => chat.Read = Math.Max(chat.Read, chat.LastID));

		private async Task ReceiveMessagesAsync(OnlineState state)
		{
			if (state.Chat > this.Chat.LastID)
			{
				try
				{
					this.Chat.Add(await this.Client.GetMessagesAsync(this.Code, this.Key, this.Chat.LastID).ConfigureAwait(false));
				}
				catch (OnlineException e) when (e.Type is not ("game" or "key"))
				{
					// The next request tries it again
				}
			}
		}

		/// <param name="to">A player, or 0 for everybody</param>
		/// <param name="submission">The same one for the same message, so it doesn't arrive twice</param>
		public async Task SendMessageAsync(int to, string text, string submission) =>
			this.Chat.Add(await this.Client.SendMessageAsync(this.Code, this.Key, to, text, submission, this.Chat.LastID).ConfigureAwait(false));
		#endregion

		/// <summary>
		/// Sends moves of the turn this device plays, or has just finished
		/// </summary>
		public Task SendMovesAsync(byte[] moves) => this.Client.SendMovesAsync(this.Code, this.Key, this.Version, moves);

		public Task<byte[]> GetMovesAsync(int version, int start) => this.Client.GetMovesAsync(this.Code, this.Key, version, start);

		private HashSet<int> ReplacedPlayers => this.State!.Players.Where(player => player.Left).Select(player => player.Id).ToHashSet();

		/// <summary>
		/// The world of a new game. It ends at once, because the server gets the game before the first turn
		/// </summary>
		public MultiplayerSession CreateStartSession()
		{
			OnlineState state = this.State!;
			Scenario? scenario = Scenario.Find(state.MapName);

			if (scenario == null && Scenario.IsMapName(state.MapName))
				throw new InvalidDataException("This version of the app doesn't have the scenario of this game.");

			if (scenario != null && state.Players.Any(player => scenario.GetNation(player.Nation) == null))
				throw new InvalidDataException("Somebody has chosen a nation that doesn't take part in this scenario. That player should leave the game and join again.");

			this.Version = 0;
			this.Revision = state.Revision;

			return CreateOnlineSession(new MultiplayerSession
			{
				Setup = new MultiplayerSetup
				{
					Name = state.Name,
					Rules = this.Rules,
					DifficultyLevel = state.Difficulty,
					CivilizationCount = Math.Max(state.Civilizations, state.Players.Count),
					Scenario = scenario,
					EarthMap = state.MapName == EarthMapName && this.MapPath.Length == 0,
					Map = (this.MapPath.Length > 0) ? CustomMap.Load(this.MapPath) : null,
					// The order is important for the teams
					Players = state.Players.Select(player => new MultiplayerPlayerSetup { Name = player.Name, NationalityID = player.Nation }).ToList()
				},
				LocalPlayers = new()
			});
		}

		public const string EarthMapName = "Earth";

		/// <summary>
		/// The turn of this player, continues where the player has left it. Also shows the result of a finished game
		/// </summary>
		public async Task<MultiplayerSession> CreateTurnSessionAsync()
		{
			OnlineState state = this.State!;

			if (!this.HasGame || this.Version != state.Version)
			{
				byte[] file = await this.Client.GetFileAsync(this.Code, this.Key, state.Version).ConfigureAwait(false);

				MultiplayerState.ReadInfo(file);
				Write(this.GamePath, file);
				this.Version = state.Version;
				SaveEntry();
			}

			return CreateOnlineSession(new MultiplayerSession
			{
				File = File.ReadAllBytes(this.GamePath),
				LocalPlayers = new() { this.PlayerID },
				Entry = this,
				StayOpen = true,
				ReplacedPlayers = state.Finished ? new() : this.ReplacedPlayers
			});
		}

		/// <summary>
		/// The world as the player saw it at the end of the last turn, until the next one arrives
		/// </summary>
		public async Task<MultiplayerSession> CreateLookSessionAsync()
		{
			// Before the first turn of this player there is only the game of the others
			byte[] file = this.HasLook ? File.ReadAllBytes(this.LookPath) :
				await this.Client.GetFileAsync(this.Code, this.Key, this.State!.Version).ConfigureAwait(false);

			MultiplayerState.ReadInfo(file);

			return CreateOnlineSession(new MultiplayerSession
			{
				File = file,
				LocalPlayers = new() { this.PlayerID },
				Entry = this,
				StayOpen = true,
				ReplacedPlayers = this.IsWatching ? this.ReplacedPlayers : new(),
				LookOnly = true
			});
		}

		private MultiplayerSession CreateOnlineSession(MultiplayerSession session, bool skip = false)
		{
			session.Save = (file, info, type) =>
			{
				switch (type)
				{
					case MultiplayerSaveType.Progress:
						Write(this.GamePath, file);
						break;

					case MultiplayerSaveType.LookBack:
						Write(this.LookPath, file);
						break;

					case MultiplayerSaveType.HandOver:
						this.Submission = Guid.NewGuid().ToString("N");
						this.Skipped = skip;
						this.GaveUp = !info.Finished && !(info.GetSeat(this.PlayerID)?.IsHuman ?? true);
						SaveEntry();
						Write(this.OutboxPath, file);
						File.Delete(this.GamePath);
						break;
				}
			};

			return session;
		}

		/// <summary>
		/// The computer plays the turn of the player who took too long. It ends at once, because the server gets the game before the next turn
		/// </summary>
		public async Task<MultiplayerSession> CreateSkipSessionAsync()
		{
			OnlineState state = await RefreshAsync().ConfigureAwait(false);

			if (!state.CanSkip || state.Actor == null)
				throw new OnlineException("turn", "The turn was played in the meantime.");

			byte[] file = await this.Client.GetFileAsync(this.Code, this.Key, state.Version).ConfigureAwait(false);

			MultiplayerState.ReadInfo(file);
			this.Version = state.Version;
			SaveEntry();

			return CreateOnlineSession(new MultiplayerSession { File = file, LocalPlayers = new(), SkippedPlayer = state.Actor.Id, ReplacedPlayers = this.ReplacedPlayers }, true);
		}

		/// <param name="on">Makes a new code, the old one can't be used any more</param>
		public async Task InviteWatchersAsync(bool on)
		{
			this.State = await this.Client.InviteWatchersAsync(this.Code, this.Key, on).ConfigureAwait(false);
			SaveEntry();
		}

		public async Task ReplaceAsync(int playerID)
		{
			this.State = await this.Client.ReplaceAsync(this.Code, this.Key, playerID).ConfigureAwait(false);
			SaveEntry();
		}

		/// <summary>
		/// The computer continues for this player, and the game is removed from this device
		/// </summary>
		public async Task LeaveAsync()
		{
			try
			{
				if (this.State is not { Finished: true } && !this.Gone && !this.IsWatching)
				{
					await this.Client.LeaveAsync(this.Code, this.Key).ConfigureAwait(false);
				}
			}
			catch (OnlineException e) when (e.Type is "game" or "key")
			{
				// The server doesn't have it any more
			}

			Delete();
		}

		/// <summary>
		/// Nobody can continue the game, only for the player who has created it
		/// </summary>
		public async Task DeleteForAllAsync()
		{
			try
			{
				await this.Client.DeleteAsync(this.Code, this.Key).ConfigureAwait(false);
			}
			catch (OnlineException e) when (e.Type is "game" or "key")
			{ }

			Delete();
		}

		/// <summary>
		/// Returns the games with something new since the last notification: the turn of this player, or messages. Used while the app is in the background
		/// </summary>
		public static async Task<List<(MultiplayerEntry Entry, string Text)>> FindNewsAsync()
		{
			List<(MultiplayerEntry, string)> result = new();

			foreach (MultiplayerEntry entry in List().Where(entry => entry.IsOnline && !entry.IsWatching && !entry.Gone && entry.State is not { Finished: true }))
			{
				try
				{
					OnlineState state = await entry.RefreshAsync().ConfigureAwait(false);

					List<string> texts = new();

					if ((state.YourTurn || state.Finished) && entry.NotifiedVersion != state.Version)
					{
						entry.NotifiedVersion = state.Version;
						entry.SaveEntry();
						texts.Add(state.Finished ? "The game is finished." : "It's your turn.");
					}

					OnlineMessage[] messages = entry.UnreadMessages.Where(message => message.Id > entry.Chat.Notified).ToArray();

					if (messages.Length > 0)
					{
						entry.Chat.Change(chat => chat.Notified = chat.LastID);
						texts.AddRange(messages.TakeLast(3).Select(message => $"{message.Name}: {message.Text}"));
					}

					if (texts.Count > 0)
					{
						result.Add((entry, string.Join("\n", texts)));
					}
				}
				catch (Exception e) when (e is OnlineException or IOException)
				{
					Console.WriteLine($"{entry.Name}: {e.Message}");
				}
			}

			return result;
		}
		#endregion
	}
}
