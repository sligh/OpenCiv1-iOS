using OpenCiv1.Enhancements;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenCiv1.Multiplayer
{
	/// <summary>
	/// An error with a text for the user. Type is one of the types of the server, or 'network' if there was no answer
	/// </summary>
	public class OnlineException : Exception
	{
		public readonly string Type;

		public OnlineException(string type, string message) : base(message)
		{
			this.Type = type;
		}

		/// <summary>The same request can work later</summary>
		public bool Temporary => this.Type is "network" or "server" or "busy";
	}

	public class OnlinePlayer
	{
		public int Id { get; set; }
		public int Nation { get; set; }
		public string Name { get; set; } = "";
		/// <summary>The computer plays for this player</summary>
		public bool Left { get; set; }
		public bool Host { get; set; }
		public bool You { get; set; }
		/// <summary>The game waits for the device of this player</summary>
		public bool Actor { get; set; }
		/// <summary>The time this player had the game open the last time, 0 if it isn't known</summary>
		public long Seen { get; set; }
		/// <summary>playing, open, or online if the app shows the list of games</summary>
		public string Activity { get; set; } = "";
	}

	/// <summary>
	/// A message between the players of a game
	/// </summary>
	public class OnlineMessage
	{
		public int Id { get; set; }
		public int From { get; set; }
		/// <summary>A player, or 0 for everybody</summary>
		public int To { get; set; }
		public string Name { get; set; } = "";
		public long Time { get; set; }
		public string Text { get; set; } = "";
	}

	/// <summary>
	/// What the server knows about a game
	/// </summary>
	public class OnlineState
	{
		public string Code { get; set; } = "";
		public string Name { get; set; } = "";
		/// <summary>lobby, playing or finished</summary>
		public string Status { get; set; } = "";
		public int Revision { get; set; }
		public int Version { get; set; }
		public int Difficulty { get; set; }
		public int Civilizations { get; set; }
		/// <summary>The name of the map and the house rules</summary>
		public string Map { get; set; } = "";
		[JsonIgnore]
		public string MapName => GameRules.Split(this.Map).MapName;
		[JsonIgnore]
		public GameRules Rules => GameRules.Split(this.Map).Rules;
		public int Current { get; set; }
		public int Turn { get; set; }
		public int Year { get; set; }
		public string Result { get; set; } = "";
		/// <summary>Hours for a turn, 0 without a limit</summary>
		public int Limit { get; set; }
		/// <summary>The time for this turn is over</summary>
		public bool Overdue { get; set; }
		/// <summary>The code for people who only watch, the server gives it only to the host. Null on older servers</summary>
		public string? Watch { get; set; }
		public long TurnStarted { get; set; }
		public long Time { get; set; }
		/// <summary>Length of the live moves of this version</summary>
		public int Moves { get; set; }
		/// <summary>The last message for this player, nothing if the server has no chat</summary>
		public int? Chat { get; set; }
		/// <summary>The time on this device when the answer arrived</summary>
		public long Received { get; set; }
		public List<OnlinePlayer> Players { get; set; } = new();

		/// <summary>The time on the server now, also when the last answer is old</summary>
		public long Now => (this.Received == 0) ? DateTimeOffset.UtcNow.ToUnixTimeSeconds() : this.Time + Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeSeconds() - this.Received);

		public IEnumerable<OnlinePlayer> Others => this.Players.Where(player => !player.You && !player.Left);
		public OnlinePlayer? You => this.Players.Find(player => player.You);
		public OnlinePlayer? Actor => this.Players.Find(player => player.Actor);
		public bool InLobby => this.Status == "lobby";
		public bool Playing => this.Status == "playing";
		public bool Finished => this.Status == "finished";
		public bool YourTurn => this.Playing && (this.You?.Actor ?? false);

		/// <summary>The computer can play this turn, because the player took too long</summary>
		public bool CanSkip => this.Playing && this.Overdue && !this.YourTurn && this.You is { Left: false };

		/// <summary>Seconds until the others can skip the turn</summary>
		public long TimeLeft => Math.Max(0, this.TurnStarted + (this.Limit * 3600L) - this.Now);

		/// <summary>The others can replace somebody who doesn't play for a week, the host can always do it</summary>
		public bool CanReplace => this.Playing && this.You is { Left: false } you && (you.Host || this.Time - this.TurnStarted >= 7 * 86400);
	}

	/// <summary>
	/// Talks to the game server, see server/README.md
	/// </summary>
	public class OnlineClient
	{
		public const string DefaultAddress = "";
		public const int MinimumPasswordLength = 4;
		public const int MaximumPasswordLength = 24;
		public const int MaximumMessageLength = 500;
		/// <summary>Before the key of somebody who only watches</summary>
		public const string WatchPrefix = "watch:";
		private const int WatchLength = 8;
		private const int MaximumLength = 4 * 1024 * 1024;

		private static readonly JsonSerializerOptions options = new() { PropertyNameCaseInsensitive = true };
		private static readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = MaximumLength };

		private readonly string address;

		private class Answer
		{
			public string? Error { get; set; }
			public string? Message { get; set; }
			public string? Key { get; set; }
			public OnlineState? Game { get; set; }
			public List<OnlineMessage>? Messages { get; set; }
			public List<string>? Features { get; set; }
		}

		public OnlineClient(string address)
		{
			this.address = address;
		}

		public async Task<(OnlineState State, string Key)> CreateAsync(string name, int difficulty, int civilizations, string map, string playerName, int nation, string password = "", int limit = 0)
		{
			Answer answer = await SendAsync("create", "", null, "", Json(new { name, difficulty, civilizations, map, nation, player = playerName, password = Normalize(password), limit })).ConfigureAwait(false);

			return (GetState(answer), answer.Key ?? throw Damaged());
		}

		/// <summary>Capital letters and spaces around it are typed by accident on a phone, so they don't matter</summary>
		private static string Normalize(string password) => password.Trim().ToLowerInvariant();

		public async Task<OnlineState> LookAsync(string code, string password = "") =>
			CheckGame(GetState(await SendAsync("look", code, null, "", (password.Trim().Length > 0) ? Json(new { password = Normalize(password) }) : null).ConfigureAwait(false)));

		/// <summary>
		/// The original game and Civilization Expanded can't be in the same online game
		/// </summary>
		public static OnlineState CheckGame(OnlineState state) => (GameRules.IsExpanded(state.Map) == Limits.Expanded) ? state :
			throw new OnlineException("game", Limits.Expanded ? "This is a game of the original Civilization. Go back to the start of the app to join it." :
				"This is a game of Civilization Expanded. Open Civilization Expanded from the start of the app to join it.");

		public async Task<(OnlineState State, string Key)> JoinAsync(string code, string playerName, int nation, string password = "")
		{
			Answer answer = await SendAsync("join", code, null, "", Json(new { nation, player = playerName, password = Normalize(password) })).ConfigureAwait(false);

			return (GetState(answer), answer.Key ?? throw Damaged());
		}

		/// <summary>
		/// The code for watching is the code of the game with the watch code behind it
		/// </summary>
		public static bool SplitWatchCode(string text, out string code, out string watch)
		{
			text = text.Replace("-", "").Replace(" ", "").ToUpperInvariant();

			bool valid = text.Length is 4 + WatchLength or 8 + WatchLength;
			code = valid ? text[..^WatchLength] : "";
			watch = valid ? text[^WatchLength..] : "";

			return valid;
		}

		/// <summary>
		/// Shows the others what happens during the turn
		/// </summary>
		public async Task SendMovesAsync(string code, string key, int version, byte[] moves) =>
			await SendAsync("moves", code, key, $"&version={version}", new ByteArrayContent(moves)).ConfigureAwait(false);

		public async Task<byte[]> GetMovesAsync(string code, string key, int version, int start) =>
			await RequestAsync("moves", code, key, $"&version={version}&start={start}", null).ConfigureAwait(false);

		public async Task<List<OnlineMessage>> GetMessagesAsync(string code, string key, int after) =>
			(await SendAsync("chat", code, key, $"&after={after}", null).ConfigureAwait(false)).Messages ?? throw Damaged();

		/// <summary>
		/// Can be repeated with the same submission text if there was no answer
		/// </summary>
		/// <param name="to">A player, or 0 for everybody</param>
		/// <returns>All messages after the given one, with the new one</returns>
		public async Task<List<OnlineMessage>> SendMessageAsync(string code, string key, int to, string text, string submission, int after) =>
			(await SendAsync("chat", code, key, $"&after={after}", Json(new { to, text, submission })).ConfigureAwait(false)).Messages ?? throw Damaged();

		/// <param name="activity">What the others see about this player: playing, open, online, or nothing if the app only checks in the background</param>
		public async Task<OnlineState> GetStateAsync(string code, string key, string activity = "") =>
			GetState(await SendAsync("state", code, key, (activity.Length > 0) ? $"&activity={activity}" : "", null).ConfigureAwait(false));

		public async Task<byte[]> GetFileAsync(string code, string key, int version) => await RequestAsync("file", code, key, $"&version={version}", null).ConfigureAwait(false);

		/// <summary>
		/// Sends the world of a new game. Revision is the state of the player list it was created for
		/// </summary>
		public async Task<OnlineState> StartAsync(string code, string key, int revision, string submission, byte[] file) =>
			GetState(await SendAsync("start", code, key, $"&revision={revision}{Describe(submission, file)}", new ByteArrayContent(file)).ConfigureAwait(false));

		/// <summary>
		/// Gives the game to the next player. Version is the one the turn started with.
		/// Can be repeated with the same submission text if there was no answer
		/// </summary>
		public async Task<OnlineState> SendTurnAsync(string code, string key, int version, string submission, byte[] file, bool skip = false) =>
			GetState(await SendAsync("turn", code, key, $"&version={version}{(skip ? "&skip=1" : "")}{Describe(submission, file)}", new ByteArrayContent(file)).ConfigureAwait(false));

		/// <summary>
		/// What the server can do: limit, watch, push. Older servers know nothing of it
		/// </summary>
		public async Task<IReadOnlyList<string>> GetFeaturesAsync() => (await SendAsync("info", "", null, "", null).ConfigureAwait(false)).Features ?? new();

		/// <summary>
		/// Makes a new code for people who only watch, or removes it. Only for the host
		/// </summary>
		public async Task<OnlineState> InviteWatchersAsync(string code, string key, bool on) =>
			GetState(await SendAsync("watch", code, key, on ? "" : "&off=1", new ByteArrayContent(Array.Empty<byte>())).ConfigureAwait(false));

		public async Task LeaveAsync(string code, string key) => await SendAsync("leave", code, key, "", new ByteArrayContent(Array.Empty<byte>())).ConfigureAwait(false);

		/// <summary>
		/// Removes the game from the server, only the player who created it can do that
		/// </summary>
		public async Task DeleteAsync(string code, string key) => await SendAsync("delete", code, key, "", new ByteArrayContent(Array.Empty<byte>())).ConfigureAwait(false);

		public async Task<OnlineState> ReplaceAsync(string code, string key, int playerID) =>
			GetState(await SendAsync("replace", code, key, $"&player={playerID}", new ByteArrayContent(Array.Empty<byte>())).ConfigureAwait(false));

		private static string Describe(string submission, byte[] file)
		{
			MultiplayerInfo info = MultiplayerState.ReadInfo(file);

			return $"&submission={submission}&next={info.CurrentPlayerID}&turn={info.Turn}&year={info.Year}" +
				(info.Finished ? $"&finished=1&result={Uri.EscapeDataString(info.Result)}" : "");
		}

		private static StringContent Json(object value) => new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

		private static OnlineState GetState(Answer answer)
		{
			OnlineState state = answer.Game ?? throw Damaged();
			state.Received = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

			return state;
		}

		private static OnlineException Damaged() => new("server", "The game server gave an unexpected answer.");

		private async Task<Answer> SendAsync(string action, string code, string? key, string parameters, HttpContent? content) =>
			Parse(await RequestAsync(action, code, key, parameters, content).ConfigureAwait(false)) ?? throw Damaged();

		private static Answer? Parse(byte[] data)
		{
			try
			{
				return JsonSerializer.Deserialize<Answer>(data, options);
			}
			catch (JsonException)
			{
				return null;
			}
		}

		/// <summary>
		/// Sends with POST if there is a content
		/// </summary>
		private async Task<byte[]> RequestAsync(string action, string code, string? key, string parameters, HttpContent? content)
		{
			using HttpRequestMessage request = new((content == null) ? HttpMethod.Get : HttpMethod.Post,
				$"{this.address}?action={action}{(code.Length > 0 ? "&code=" + Uri.EscapeDataString(code) : "")}{parameters}") { Content = content };

			if (key != null)
			{
				bool watching = key.StartsWith(WatchPrefix, StringComparison.Ordinal);

				request.Headers.Add(watching ? "X-Watch-Key" : "X-Player-Key", watching ? key[WatchPrefix.Length..] : key);
			}

			HttpStatusCode status;
			byte[] data;

			try
			{
				using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(false);

				status = response.StatusCode;
				data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
			}
			catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
			{
				throw new OnlineException("network", "The game server can't be reached. Please check the internet connection.");
			}

			if (status == HttpStatusCode.OK)
				return data;

			Answer? answer = Parse(data);

			throw (answer?.Error != null) ? new OnlineException(answer.Error, answer.Message ?? "The server refused the request.") :
				new OnlineException("server", $"The game server doesn't work at the moment ({(int)status}).");
		}
	}
}
