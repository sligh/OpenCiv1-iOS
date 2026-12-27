using OpenCiv1.Multiplayer;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// A stand-in for server/public/index.php with the same rules, everything is in memory
	/// </summary>
	public class TestServer : IDisposable
	{
		private class Refused : Exception
		{
			public readonly int Status;
			public readonly string Type;

			public Refused(int status, string type) : base($"Refused: {type}")
			{
				this.Status = status;
				this.Type = type;
			}
		}

		private class Player
		{
			public int Nation;
			public int ID => this.Nation & 7;
			public string Name = "";
			public string Key = "";
			public bool Left = false;
			public long Seen = 0;
			public string Activity = "open";
		}

		private class Game
		{
			public string Code = "";
			public JsonObject State = new();
			public List<Player> Players = new();
			public List<byte[]> Files = new();
			public Player Host = null!;
			public string Submission = "";
			public string Password = "";
			public List<(string Submission, OnlineMessage Message)> Messages = new();
			public int NextMessage = 1;
			public string Watch = "";
			public int Limit = 0;
			public bool Overdue => this.Limit > 0 && this.Status == "playing" && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (long)this.State["turnstarted"]! >= this.Limit * 3600;

			public OnlineMessage[] MessagesFor(Player player, int after) => this.Messages.Select(item => item.Message)
				.Where(message => message.Id > after && (message.To == 0 || message.To == player.ID || message.From == player.ID)).ToArray();

			public Dictionary<int, byte[]> Moves = new();

			public string Status { get => (string)this.State["status"]!; set => this.State["status"] = value; }
			public int Revision => (int)this.State["revision"]!;

			public Player? Actor
			{
				get
				{
					Player[] players = this.Players.Where(player => !player.Left).OrderBy(player => player.ID).ToArray();

					return (this.Status != "playing") ? null : players.FirstOrDefault(player => player.ID >= (int)this.State["current"]!) ?? players.FirstOrDefault();
				}
			}

			public void Change()
			{
				this.State["revision"] = this.Revision + 1;
				this.State["version"] = this.Files.Count;
			}
		}

		private readonly HttpListener listener = new();
		private readonly Dictionary<string, Game> games = new();
		public readonly string Address;
		/// <summary>The next answer to this action is lost after the server has done its work</summary>
		public string LoseAnswer = "";
		public bool Offline = false;
		/// <summary>The answer to this action waits until it's changed</summary>
		public volatile string HoldAnswer = "";

		public TestServer(int port = 0)
		{
			port = (port == 0) ? 20000 + Random.Shared.Next(20000) : port;

			this.Address = $"http://localhost:{port}/";
			this.listener.Prefixes.Add(this.Address);
			this.listener.Start();
			_ = Task.Run(Listen);
		}

		public string[] OpenGames
		{
			get { lock (this.games) return this.games.Values.Where(game => game.Status == "lobby" && game.Players.Count == 1).Select(game => game.Code).ToArray(); }
		}

		public string GetPassword(string code)
		{
			lock (this.games) return this.games[code].Password;
		}

		/// <summary>Moves the beginning of the turn into the past</summary>
		public void PassTime(string code, int hours)
		{
			lock (this.games) this.games[code].State["turnstarted"] = (long)this.games[code].State["turnstarted"]! - (hours * 3600);
		}

		public void Dispose() => this.listener.Close();

		private async Task Listen()
		{
			while (this.listener.IsListening)
			{
				HttpListenerContext context;

				try
				{
					context = await this.listener.GetContextAsync();
				}
				catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
				{
					return;
				}

				string action = context.Request.QueryString["action"] ?? "";
				int status = 200;
				byte[] answer;

				while (this.HoldAnswer == action && action.Length > 0 && this.listener.IsListening)
				{
					await Task.Delay(10);
				}

				if (this.Offline)
				{
					context.Response.Abort();
					continue;
				}

				try
				{
					MemoryStream body = new();
					context.Request.InputStream.CopyTo(body);
					lock (this.games) answer = Handle(action, context.Request, body.ToArray());
				}
				catch (Refused e)
				{
					status = e.Status;
					answer = JsonSerializer.SerializeToUtf8Bytes(new { error = e.Type, message = e.Message });
				}

				if (this.LoseAnswer == action)
				{
					this.LoseAnswer = "";
					context.Response.Abort();
					continue;
				}

				context.Response.StatusCode = status;
				context.Response.OutputStream.Write(answer);
				context.Response.Close();
			}
		}

		private static byte[] Describe(Game game, Player? you, string? key = null)
		{
			JsonObject state = (JsonObject)game.State.DeepClone();
			state["code"] = game.Code;
			state["time"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
			state["moves"] = game.Moves.GetValueOrDefault(game.Files.Count, Array.Empty<byte>()).Length;
			state["players"] = new JsonArray(game.Players.Select(player => (JsonNode)new JsonObject
			{
				["id"] = player.ID, ["nation"] = player.Nation, ["name"] = player.Name, ["left"] = player.Left,
				["host"] = player == game.Host, ["you"] = player == you, ["actor"] = player == game.Actor,
				["seen"] = player.Seen, ["activity"] = player.Activity
			}).ToArray());

			state["limit"] = game.Limit;
			state["overdue"] = game.Overdue;
			state["watch"] = (you != null && you == game.Host) ? game.Watch : "";

			if (you != null)
			{
				state["chat"] = game.MessagesFor(you, 0).LastOrDefault()?.Id ?? 0;
			}

			JsonObject answer = new() { ["game"] = state };

			if (key != null)
			{
				answer["key"] = key;
			}

			return Encoding.UTF8.GetBytes(answer.ToJsonString());
		}

		private static Player AddPlayer(Game game, JsonObject data)
		{
			Player player = new() { Nation = (int)data["nation"]!, Name = (string)data["player"]!, Key = Guid.NewGuid().ToString("N") };

			if (player.ID == 0)
				throw new Refused(400, "request");
			if (game.Players.Any(other => other.ID == player.ID))
				throw new Refused(409, "nation");

			game.Players.Add(player);

			return player;
		}

		private void Remove(Game game, Player player)
		{
			player.Left = true;

			if (game.Players.All(other => other.Left))
			{
				this.games.Remove(game.Code);
				return;
			}

			if (game.Host == player)
			{
				game.Host = game.Players.First(other => !other.Left);
			}

			game.Change();
		}

		private byte[] Handle(string action, HttpListenerRequest request, byte[] body)
		{
			string Query(string name) => request.QueryString[name] ?? "";

			if (action == "info")
				return Encoding.UTF8.GetBytes("{\"service\":\"OpenCiv1\",\"protocol\":1,\"features\":[\"limit\",\"watch\"]}");

			if (action == "create")
			{
				JsonObject data = JsonNode.Parse(body)!.AsObject();
				string password = (string?)data["password"] ?? "";

				if (password.Length is > 0 and < 4)
					throw new Refused(400, "request");

				Game newGame = new() { Code = ((password.Length > 0) ? $"T{100 + this.games.Count}" : $"TEST{1000 + this.games.Count}").Replace('0', 'A').Replace('1', 'B'), Password = password, Limit = (int?)data["limit"] ?? 0 };
				newGame.State = new JsonObject
				{
					["name"] = (string)data["name"]!, ["status"] = "lobby", ["revision"] = 0, ["version"] = 0, ["difficulty"] = (int)data["difficulty"]!,
					["civilizations"] = (int)data["civilizations"]!, ["map"] = (string)data["map"]!, ["current"] = 0, ["turn"] = 0, ["year"] = -4000, ["result"] = "",
					["turnstarted"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
				};
				newGame.Host = AddPlayer(newGame, data);
				newGame.Change();
				this.games[newGame.Code] = newGame;

				return Describe(newGame, newGame.Host, newGame.Host.Key);
			}

			Game game = this.games.GetValueOrDefault(Query("code").Replace("-", "").ToUpperInvariant()) ?? throw new Refused(404, "game");

			if (action is "look" or "join" && game.Password.Length > 0 && ((body.Length > 0) ? (string?)JsonNode.Parse(body)!["password"] : "") != game.Password)
				throw new Refused(403, "password");

			if (action == "look")
				return Describe(game, null);

			if (action == "join")
			{
				if (game.Status != "lobby")
					throw new Refused(409, "started");
				if (game.Players.Count >= (int)game.State["civilizations"]!)
					throw new Refused(409, "full");

				Player player = AddPlayer(game, JsonNode.Parse(body)!.AsObject());
				game.Change();

				return Describe(game, player, player.Key);
			}

			bool watching = game.Watch.Length > 0 && request.Headers["X-Watch-Key"] == game.Watch && (action is "state" or "file" || (action == "moves" && request.HttpMethod == "GET"));
			Player member = game.Players.Find(player => player.Key == request.Headers["X-Player-Key"]) ?? (watching ? null! : throw new Refused(403, "key"));

			switch (action)
			{
				case "state":
					if (member != null && Query("activity") is "open" or "playing" or "online")
					{
						member.Seen = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
						member.Activity = Query("activity");
					}

					return Describe(game, member);

				case "file":
					int version = int.Parse(Query("version"));

					return (version >= 1 && version <= game.Files.Count) ? game.Files[version - 1] : throw new Refused(404, "version");

				case "moves":
					int moveVersion = int.Parse(Query("version"));
					byte[] moves = game.Moves.GetValueOrDefault(moveVersion, Array.Empty<byte>());

					if (request.HttpMethod != "POST")
						return moves[Math.Min(moves.Length, int.Parse(Query("start")))..];

					if (member != game.Actor || moveVersion != game.Files.Count)
						throw new Refused(409, "turn");

					game.Moves[moveVersion] = moves.Concat(body).ToArray();

					return Describe(game, member);

				case "chat":
					if (request.HttpMethod == "POST")
					{
						JsonObject data = JsonNode.Parse(body)!.AsObject();
						string text = ((string)data["text"]!).Trim();
						string submission = (string)data["submission"]!;
						int to = (int)data["to"]!;

						if (member.Left)
							throw new Refused(403, "left");
						if (text.Length == 0)
							throw new Refused(400, "request");
						if (to != 0 && (to == member.ID || !game.Players.Any(player => player.ID == to && !player.Left)))
							throw new Refused(409, "player");

						if (!game.Messages.Any(item => item.Submission == submission && item.Message.From == member.ID))
						{
							game.Messages.Add((submission, new OnlineMessage { Id = game.NextMessage++, From = member.ID, To = to, Name = member.Name, Time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Text = text }));
						}
					}

					return JsonSerializer.SerializeToUtf8Bytes(new { messages = game.MessagesFor(member, int.Parse(Query("after"))) });

				case "watch":
					if (member != game.Host)
						throw new Refused(403, "host");

					game.Watch = (Query("off") == "1") ? "" : Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
					game.Change();

					return Describe(game, member);

				case "delete":
					if (member != game.Host)
						throw new Refused(403, "host");

					this.games.Remove(game.Code);

					return Encoding.UTF8.GetBytes("{\"deleted\":true}");

				case "start":
				case "turn":
					if (Query("submission") == game.Submission)
						return Describe(game, member);

					if (action == "start")
					{
						if (member != game.Host)
							throw new Refused(403, "host");
						if (game.Status != "lobby")
							throw new Refused(409, "started");
						if (int.Parse(Query("revision")) != game.Revision)
							throw new Refused(409, "changed");

						game.Status = "playing";
					}
					else if (member != game.Actor && !(Query("skip") == "1" && game.Overdue && !member.Left))
					{
						throw new Refused(409, "turn");
					}
					else if (int.Parse(Query("version")) != game.Files.Count)
					{
						throw new Refused(409, "version");
					}

					game.State["current"] = int.Parse(Query("next"));
					game.State["turn"] = int.Parse(Query("turn"));
					game.State["year"] = int.Parse(Query("year"));
					game.State["turnstarted"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

					if (Query("finished") == "1")
					{
						game.Status = "finished";
						game.State["result"] = Query("result");
					}

					game.Submission = Query("submission");
					game.Files.Add(body);
					game.Change();

					return Describe(game, member);

				case "leave":
					if (game.Status != "lobby")
					{
						Remove(game, member);
					}
					else if (member == game.Host)
					{
						this.games.Remove(game.Code);
					}
					else
					{
						game.Players.Remove(member);
						game.Messages.RemoveAll(item => item.Message.From == member.ID || item.Message.To == member.ID);
						game.Change();
					}

					return Encoding.UTF8.GetBytes("{\"left\":true}");

				case "replace":
					if (member != game.Host)
						throw new Refused(403, "host");

					Remove(game, game.Players.First(player => player.ID == int.Parse(Query("player"))));

					return Describe(game, member);

				default:
					throw new Refused(404, "action");
			}
		}
	}
}
