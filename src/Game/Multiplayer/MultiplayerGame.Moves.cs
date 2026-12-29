using OpenCiv1.Graphics;

namespace OpenCiv1.Multiplayer
{
	// Records the moves each person could see while the others played, plays them back,
	// and lets a person stay in the game while waiting for the next turn
	public partial class MultiplayerGame
	{
		/// <summary>The key that plays the moves of the others again</summary>
		public const int PlaybackKey = 'j';

		// What the player saw at the end of the last turn
		private byte[]? lookFile = null;
		private bool looking = false;
		// The units on the map during the playback or while the others move, instead of the ones of the game
		private Dictionary<(int PlayerID, int UnitID), (UnitTypeEnum Type, GPoint Position)>? overlay = null;
		// What the player has already seen live
		private readonly List<MultiplayerMove> seenMoves = new();
		private volatile bool announced = false;
		private volatile bool playbackOffered = false;
		private volatile bool playbackRunning = false;

		/// <summary>The question about the playback is on the screen. The first answer plays the moves</summary>
		public bool PlaybackOffered => this.playbackOffered;

		/// <summary>Any key ends the playback</summary>
		public bool PlaybackRunning => this.playbackRunning;

		public bool HasMoves => !this.LookOnly && this.state.Moves[this.Data.HumanPlayerID & 7].Count > 0;

		#region Recording
		private IEnumerable<int> GetWitnesses(int playerID, int visibility) =>
			this.Humans.Where(id => id != playerID && (visibility & (0x1 << id)) != 0);

		/// <param name="visibility">The players who saw the unit before or after the move, as bits</param>
		public void RecordMove(int playerID, int unitID, UnitTypeEnum unitType, GPoint from, GPoint to, int visibility)
		{
			foreach (int id in GetWitnesses(playerID, visibility))
			{
				List<MultiplayerMove> moves = this.state.Moves[id];
				MultiplayerMove move = new() { Type = MultiplayerMoveType.Move, PlayerID = playerID, UnitID = unitID, UnitType = unitType, From = from, To = to };

				// A city is taken before the move is complete, but it looks better the other way around
				if (moves.Count > 0 && moves[^1].Type == MultiplayerMoveType.City && moves[^1].PlayerID == playerID && moves[^1].To == to)
				{
					moves.Insert(moves.Count - 1, move);
				}
				else
				{
					this.state.AddMove(id, move);
				}

				SendLive(id, move);
			}
		}

		/// <summary>
		/// Shows the move to a player who waits for the turn with the game open
		/// </summary>
		private void SendLive(int playerID, MultiplayerMove move)
		{
			if (this.session.StayOpen)
			{
				if (this.session.IsLocal(playerID))
				{
					this.session.IncomingMoves.Enqueue(move);
				}
				else
				{
					this.session.OutgoingMoves.Enqueue((playerID, move));
				}
			}
		}

		private void RecordAttack(MultiplayerMove move, int visibility)
		{
			foreach (int id in GetWitnesses(move.PlayerID, visibility | (0x1 << move.OtherPlayerID)))
			{
				this.state.AddMove(id, move);
				SendLive(id, move);
			}
		}

		private void RecordCity(int playerID, int ownerID, GPoint position, bool captured, string text)
		{
			foreach (int id in GetWitnesses(playerID, this.Data.MapVisibility[position.X, position.Y] | (0x1 << ownerID)))
			{
				MultiplayerMove move = new() { Type = MultiplayerMoveType.City, PlayerID = playerID, OtherPlayerID = ownerID, From = position, To = position, Won = captured, Text = text };

				this.state.AddMove(id, move);
				SendLive(id, move);
			}
		}
		#endregion

		#region Playback
		private void OfferPlayback(int playerID)
		{
			// What was seen live is not offered again, but the player can still repeat everything
			List<MultiplayerMove> moves = new();
			int seen = 0;

			foreach (MultiplayerMove move in this.state.Moves[playerID])
			{
				if (seen < this.seenMoves.Count && this.seenMoves[seen].IsSame(move))
				{
					seen++;
				}
				else
				{
					moves.Add(move);
				}
			}

			int count = moves.Count;

			if (count == 0)
				return;

			this.playbackOffered = true;
			int answer = this.parent.MenuBoxDialog.ShowDialog($"We saw {count} {((seen > 0) ? "more " : "")}{((count == 1) ? "move" : "moves")} of the others\nsince our last turn.\n Play back the moves\n Start my turn\n", 80, 72);
			this.playbackOffered = false;

			if (answer == 0)
			{
				PlayBack(playerID, moves);
			}
		}

		/// <summary>
		/// Plays the moves again for the player at the screen
		/// </summary>
		public void PlayBackAgain()
		{
			if (this.HasMoves && !this.Background)
			{
				PlayBack(this.Data.HumanPlayerID, this.state.Moves[this.Data.HumanPlayerID]);
			}
		}

		private bool SkipRequested => this.parent.kbhit() != 0 ||
			(this.parent.HasNewMouseEvent() && this.parent.PeekMouseEvent().Buttons != MouseButtonsEnum.None);

		/// <summary>
		/// The units the player can see now
		/// </summary>
		private Dictionary<(int, int), (UnitTypeEnum, GPoint)> GetVisibleUnits(int playerID)
		{
			Dictionary<(int, int), (UnitTypeEnum, GPoint)> units = new();

			for (int i = 0; i < 8; i++)
			{
				for (int j = 0; j < 128; j++)
				{
					Unit unit = this.Players[i].Units[j];

					if (unit.UnitType != UnitTypeEnum.None && (i == playerID || (unit.VisibleByPlayer & (0x1 << playerID)) != 0))
					{
						units[(i, j)] = (unit.UnitType, unit.Position);
					}
				}
			}

			return units;
		}

		private void PlayBack(int playerID, IReadOnlyList<MultiplayerMove> moves)
		{
			int oldX = this.parent.Var_d4cc_MapViewX;
			int oldY = this.parent.Var_d75e_MapViewY;

			// Foreign units that have moved appear with their first move
			this.overlay = GetVisibleUnits(playerID);

			foreach (MultiplayerMove move in moves)
			{
				this.overlay.Remove((move.PlayerID, move.UnitID));
			}

			// Own units that were destroyed
			foreach (MultiplayerMove move in moves.Where(move => move.Type == MultiplayerMoveType.Attack && move.OtherPlayerID == playerID))
			{
				this.overlay[(playerID, move.OtherUnitID)] = (move.OtherUnitType, move.To);
			}

			this.parent.CommonTools.ClearKeyboardAndMouseEvents();
			this.playbackRunning = true;

			try
			{
				this.parent.MapManagement.DrawVisibleMap(playerID, oldX, oldY);

				for (int i = 0; i < moves.Count && !this.SkipRequested; i++)
				{
					ShowMove(playerID, moves[i], $"{i + 1} of {moves.Count}", true);
				}
			}
			finally
			{
				this.playbackRunning = false;
				this.overlay = null;
			}

			this.parent.CommonTools.ClearKeyboardAndMouseEvents();
			this.parent.MapManagement.DrawVisibleMap(playerID, oldX, oldY);
		}

		private bool IsInView(GPoint position)
		{
			int x = this.parent.MapManagement.AdjustXPosition(position.X - this.parent.Var_d4cc_MapViewX);

			return x >= 1 && x <= 13 && position.Y >= this.parent.Var_d75e_MapViewY && position.Y <= this.parent.Var_d75e_MapViewY + 11;
		}

		/// <param name="center">Moves the map if the move is somewhere else. Otherwise nothing is drawn then</param>
		private void ShowMove(int playerID, MultiplayerMove move, string progress, bool center)
		{
			Dictionary<(int, int), (UnitTypeEnum, GPoint)> units = this.overlay!;
			(int, int) key = (move.PlayerID, move.UnitID);
			(int, int) otherKey = (move.OtherPlayerID, move.OtherUnitID);
			(UnitTypeEnum, GPoint) attacker = (move.UnitType, move.From);
			(UnitTypeEnum, GPoint) defender = (move.OtherUnitType, move.To);

			// The unit may have been somewhere else before it was seen again
			if (move.Type != MultiplayerMoveType.City && units.Remove(key, out (UnitTypeEnum, GPoint) old))
			{
				DrawOverlayCell(playerID, old.Item2);
			}

			bool visible = IsInView(move.From) && IsInView(move.To);

			if (!visible && center)
			{
				this.parent.MapManagement.DrawVisibleMap(playerID, this.parent.MapManagement.AdjustXPosition(move.To.X - 7), Math.Clamp(move.To.Y - 6, 0, 38));
				visible = true;
			}

			if (visible)
			{
				DrawMoveText(move, progress);
			}

			switch (move.Type)
			{
				case MultiplayerMoveType.Move:
					if (visible)
					{
						DrawOverlayCell(playerID, move.From);
						Slide(move, 16);
					}

					units[key] = (move.UnitType, move.To);
					DrawOverlayCell(playerID, move.To);
					break;

				case MultiplayerMoveType.Attack:
					(int, int) loser = move.Won ? otherKey : key;

					units[otherKey] = defender;

					if (visible)
					{
						units[key] = attacker;
						DrawOverlayCell(playerID, move.From);
						DrawOverlayCell(playerID, move.To);
						Wait(10);

						units.Remove(key);
						DrawOverlayCell(playerID, move.From);
						Slide(move, 8);
						this.parent.CommonTools.PlayTune((short)((this.Data.Units[(int)move.UnitType].AttackStrength > 4) ? 41 : 39), 0);
						units[key] = attacker;

						for (int i = 0; i < 6; i++)
						{
							if ((i & 1) == 0)
							{
								units.Remove(loser);
							}
							else
							{
								units[loser] = move.Won ? defender : attacker;
							}

							DrawOverlayCell(playerID, move.From);
							DrawOverlayCell(playerID, move.To);
							Wait(8);
						}
					}

					units[key] = attacker;
					units.Remove(loser);
					DrawOverlayCell(playerID, move.From);
					DrawOverlayCell(playerID, move.To);
					break;

				case MultiplayerMoveType.City:
					DrawOverlayCell(playerID, move.To);
					break;
			}

			if (visible)
			{
				Wait(move.Type switch { MultiplayerMoveType.Move => 8, MultiplayerMoveType.Attack => 20, _ => 90 });
			}
		}

		private void Wait(int time)
		{
			for (int i = 0; i < time && !this.SkipRequested; i += 5)
			{
				this.parent.CommonTools.WaitTimer(5);
			}
		}

		private (int X, int Y) GetScreenPosition(GPoint position) =>
			((this.parent.MapManagement.AdjustXPosition(position.X - this.parent.Var_d4cc_MapViewX) * 16) + 80, ((position.Y - this.parent.Var_d75e_MapViewY) * 16) + 8);

		private int GetUnitBitmap(int playerID, UnitTypeEnum type) => this.parent.Array_d4ce[64 + (playerID * Limits.UnitBitmaps) + (int)type];

		/// <summary>
		/// Moves the picture of the unit from its position towards the target, 16 pixels are the complete way
		/// </summary>
		private void Slide(MultiplayerMove move, int length)
		{
			int directionX = move.To.X - move.From.X;
			int directionY = move.To.Y - move.From.Y;

			// Around the world
			if (Math.Abs(directionX) > 40)
			{
				directionX = -Math.Sign(directionX);
			}

			if (Math.Abs(directionX) > 1 || Math.Abs(directionY) > 1)
				return;

			CRectangle screen = this.parent.Var_aa_Screen0_Rectangle;
			CRectangle buffer = this.parent.Var_19d4_Screen1_Rectangle;
			(int x, int y) = GetScreenPosition(move.From);

			this.parent.Graphics.DrawImage(screen, 80, 0, 240, 200, buffer, 80, 0);

			for (int i = 0; i <= length && !this.SkipRequested; i++)
			{
				int newX = x + (directionX * i);
				int newY = y + (directionY * i);

				this.parent.Graphics.DrawBitmapToScreen(screen, newX + 1, newY + 1, GetUnitBitmap(move.PlayerID, move.UnitType));
				this.parent.CommonTools.WaitTimer(1);
				this.parent.Graphics.DrawImage(buffer, newX, newY, 16, 16, screen, newX, newY);
			}
		}

		private void DrawOverlayCell(int playerID, GPoint cell)
		{
			(int x, int y) = GetScreenPosition(cell);

			if (x >= 320 || y < 8 || y >= 200)
				return;

			if ((this.Data.MapVisibility[cell.X, cell.Y] & (0x1 << playerID)) != 0)
			{
				this.parent.MapManagement.DrawCellWithUnit(cell.X, cell.Y);
			}
			else
			{
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, x, y, 16, 16, 0);
				DrawOverlayUnits(cell.X, cell.Y);
			}
		}

		/// <summary>
		/// Draws the units of the playback in a cell of the map
		/// </summary>
		/// <returns>False if the map shows the units of the game</returns>
		public bool DrawOverlayUnits(int cellX, int cellY)
		{
			if (this.overlay == null)
				return false;

			GPoint cell = new(cellX, cellY);
			(int x, int y) = GetScreenPosition(cell);

			foreach (((int owner, int _), (UnitTypeEnum type, GPoint position)) in this.overlay)
			{
				// Units in a city or on a ship can't be seen
				if (position == cell && !this.parent.MapManagement.GetVisibleTerrainImprovements(cellX, cellY).HasFlag(TerrainImprovementFlagsEnum.City) &&
					(this.Data.Units[(int)type].MovementType != UnitMovementTypeEnum.Land || this.parent.MapManagement.GetTerrainType(cell) != TerrainTypeEnum.Water))
				{
					this.parent.Graphics.DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, x + 1, y + 1, GetUnitBitmap(owner, type));
				}
			}

			return true;
		}

		/// <summary>
		/// Describes the move in the panel beside the map
		/// </summary>
		private void DrawMoveText(MultiplayerMove move, string progress)
		{
			List<string> lines = new() { this.Players[move.PlayerID].Nation };

			switch (move.Type)
			{
				case MultiplayerMoveType.Move:
					lines.Add(this.Data.Units[(int)move.UnitType].Name);
					break;

				case MultiplayerMoveType.Attack:
					lines.AddRange(new[] { this.Data.Units[(int)move.UnitType].Name, move.Won ? "defeats" : "loses against", this.Players[move.OtherPlayerID].Nation, this.Data.Units[(int)move.OtherUnitType].Name });
					break;

				case MultiplayerMoveType.City:
					lines.AddRange(move.Text.Split('\n'));
					break;
			}

			this.parent.DrawTools.F0_1238_1bb2_FillRectangleWithShadow(0, 97, 80, 103);
			this.parent.Var_aa_Screen0_Rectangle.FontID = 1;

			for (int i = 0; i < lines.Count && i < 7; i++)
			{
				this.parent.DrawTools.DrawStringToScreen0(this.parent.LanguageTools.F0_2f4d_04f7_TrimStringToWidth(lines[i], 74), 4, 100 + (i * 9), 0);
			}

			this.parent.DrawTools.DrawStringToScreen0(progress, 4, 178, 0);
		}
		#endregion

		#region Waiting for the turn
		/// <summary>
		/// The map has to stop waiting for an input, call HandleNews
		/// </summary>
		public bool HasNews => this.LookOnly && (this.session.Next != null || !this.session.IncomingMoves.IsEmpty || (this.session.TurnReady && !this.announced));

		/// <returns>True if the player wants to begin the turn</returns>
		public bool HandleNews()
		{
			if (this.LookOnly && this.session.TurnReady && !this.announced)
			{
				this.announced = true;
				this.parent.CommonTools.PlayTune(38, 0);
			}

			if (this.LookOnly && this.session.Next == null)
			{
				ShowLiveMoves();
			}

			return this.LookOnly && this.session.Next != null;
		}

		/// <summary>
		/// Shows what the others do at the moment. A touch interrupts it, and the rest follows afterwards
		/// </summary>
		private void ShowLiveMoves()
		{
			int playerID = this.Data.HumanPlayerID;

			while (this.session.Next == null && !this.SkipRequested && this.session.IncomingMoves.TryDequeue(out MultiplayerMove? move))
			{
				// Don't take the map away from somebody who looks at something else
				bool center = Environment.TickCount64 - Interlocked.Read(ref this.session.LastTouch) > 8000;

				this.overlay ??= GetVisibleUnits(playerID);
				this.seenMoves.Add(move);
				ShowMove(playerID, move, "live", center);

				// This game is only for looking, so it can follow the real one
				if (move.Type == MultiplayerMoveType.City)
				{
					int cityID = this.parent.MapManagement.GetCityByLocation(move.To.X, move.To.Y);

					if (cityID >= 0 && cityID < this.Data.Cities.Length && this.Data.Cities[cityID].Position == move.To && move.Won)
					{
						this.Data.Cities[cityID].PlayerID = (short)move.PlayerID;
						this.parent.MapManagement.SetCityOwner(move.To.X, move.To.Y, move.PlayerID);
					}

					foreach ((int, int) key in this.overlay.Where(item => item.Key.PlayerID == move.OtherPlayerID && item.Value.Position == move.To).Select(item => item.Key).ToArray())
					{
						this.overlay.Remove(key);
					}

					DrawOverlayCell(playerID, move.To);
				}
			}
		}

		/// <summary>
		/// The player can look at everything, but not change it
		/// </summary>
		/// <returns>True if the next turn was loaded</returns>
		private void PrepareLook(int playerID)
		{
			this.Data.PlayerFlags = this.HumanFlags;
			this.parent.Var_6b90_CurrentPlayer = playerID;

			foreach (Unit unit in this.Players[playerID].Units)
			{
				unit.RemainingMoves = 0;
			}
		}

		private bool LookAround()
		{
			int playerID = GetScreenPlayer();

			LeaveBackground(playerID);

			this.announced = false;
			this.overlay = null;
			this.lastScreenPlayerID = playerID;
			this.parent.Var_6b90_CurrentPlayer = playerID;
			this.parent.Var_d760_HumanPlayerMessageFlag = false;
			this.parent.Var_6b92 = 0;
			this.parent.GameEngine.ResetPopulationReport();
			this.parent.StartGameMenu.LoadGovernmentImage();
			this.parent.CommonTools.StartPaletteCycleSlots();
			CenterMap(playerID);
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();
			PrepareLook(playerID);

			if (!this.session.StayOpen)
			{
				this.parent.MenuBoxDialog.ShowDialog("Another player is moving.\nYou can look around,\nbut you can't change anything.\n", 80, 80);
			}

			while (true)
			{
				this.parent.Var_df60 = 1;
				this.parent.PlayerTurn.F0_1403_000e_PlayerTurn(playerID);
				this.parent.Var_df60 = 0;
				this.mapPositions[playerID] = new GPoint(this.parent.Var_d4cc_MapViewX, this.parent.Var_d75e_MapViewY);

				if (this.parent.Var_dc48_GameEndType != 0 || !this.session.StayOpen)
					return false;

				if (this.session.Next is MultiplayerSession next)
				{
					this.session.Next = null;
					this.session.TurnReady = false;

					if (next.LookOnly)
					{
						// Somebody who watches gets the latest world, and the map stays where it is
						this.overlay = null;
						LoadGame(next.File!, next.ReplacedPlayers);
						playerID = GetScreenPlayer();
						PrepareLook(playerID);
						continue;
					}

					this.session.LookOnly = false;
					this.looking = false;
					this.lastScreenPlayerID = -1;
					this.overlay = null;
					LoadGame(next.File!, next.ReplacedPlayers);
					return true;
				}
			}
		}
		#endregion
	}
}
