using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;

namespace OpenCiv1.Multiplayer
{
	/// <summary>
	/// The house rule of teams: allies can't fight each other, know the same parts of the world, and win together
	/// </summary>
	public partial class MultiplayerGame
	{
		/// <summary>
		/// Also for somebody who has left, the computer then leads an ally
		/// </summary>
		/// <returns>0 without a team</returns>
		public int GetTeam(int playerID) => this.parent.Rules.GetTeam(this.Info.Seats.FindIndex(seat => seat.PlayerID == playerID));

		public bool IsAlly(int playerID, int otherPlayerID) => playerID != otherPlayerID && GetTeam(playerID) is > 0 and int team && GetTeam(otherPlayerID) == team;

		private int[] GetAllies(int playerID) => (this.parent.Rules.Teams == TeamRule.None) ? Array.Empty<int>() :
			Enumerable.Range(1, 7).Where(id => IsActive(id) && IsAlly(playerID, id)).ToArray();

		/// <summary>
		/// The allies know each other from the beginning. Peace and embassies can't be lost, so it's repeated in each round
		/// </summary>
		private void ConnectAllies()
		{
			for (int i = 1; i < 8; i++)
			{
				foreach (int ally in IsActive(i) ? GetAllies(i) : Array.Empty<int>())
				{
					this.Players[i].Diplomacy[ally] = (this.Players[i].Diplomacy[ally] | DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.FormalContact |
						DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.EmbassyEstablished) & ~(DiplomacyFlagsEnum.WarDeclared | DiplomacyFlagsEnum.Vendetta);
				}
			}
		}

		/// <summary>
		/// Before the turn: the player learns what the allies know
		/// </summary>
		private void ShareVision(int playerID)
		{
			int[] allies = GetAllies(playerID);

			if (allies.Length == 0)
				return;

			ConnectAllies();
			CaptureView(this.Data.HumanPlayerID);

			ushort own = (ushort)(0x1 << playerID);
			int others = allies.Sum(id => 0x1 << id);
			GBitmap map = this.Data.Map;

			void Learn(int x, int y, Func<int, byte> getImprovements, Func<int, sbyte> getCitySize)
			{
				int cell = (y * MultiplayerState.MapWidth) + x;

				this.Data.MapVisibility[x, y] |= own;
				this.state.KnownImprovements[playerID][cell] = getImprovements(cell);

				foreach (City city in this.Data.Cities)
				{
					if (city.Status != CityStatusEnum.Invalid && city.Position.X == x && city.Position.Y == y)
					{
						this.state.KnownCitySizes[playerID][city.ID] = getCitySize(city.ID);
					}
				}
			}

			// New land, as the ally knows it. The computer has no memory of its own, it always knows the real map
			for (int y = 0; y < MultiplayerState.MapHeight; y++)
			{
				for (int x = 0; x < MultiplayerState.MapWidth; x++)
				{
					int visibility = this.Data.MapVisibility[x, y];

					if ((visibility & own) == 0 && (visibility & others) != 0)
					{
						int ally = allies.First(id => (visibility & (0x1 << id)) != 0);

						Learn(x, y, cell => IsHuman(ally) ? this.state.KnownImprovements[ally][cell] : GetImprovements(map, x, y),
							city => IsHuman(ally) ? this.state.KnownCitySizes[ally][city] : this.Data.Cities[city].ActualSize);
					}
				}
			}

			// What the cities and units of the allies have in sight is up to date
			foreach (int ally in allies)
			{
				IEnumerable<(GPoint Position, int Range)> places = this.Data.Cities.Where(city => city.Status != CityStatusEnum.Invalid && city.PlayerID == ally).Select(city => (city.Position, 2))
					.Concat(this.Players[ally].Units.Where(unit => unit.UnitType != UnitTypeEnum.None).Select(unit => (unit.Position, 1)));

				foreach ((GPoint position, int range) in places.ToArray())
				{
					for (int y = Math.Max(0, position.Y - range); y <= Math.Min(MultiplayerState.MapHeight - 1, position.Y + range); y++)
					{
						for (int i = -range; i <= range; i++)
						{
							int x = this.parent.MapManagement.AdjustXPosition(position.X + i);

							if ((this.Data.MapVisibility[x, y] & (0x1 << ally)) != 0)
							{
								int row = y;
								Learn(x, y, _ => GetImprovements(map, x, row), city => this.Data.Cities[city].ActualSize);
							}
						}
					}
				}
			}

			for (int i = 0; i < 8; i++)
			{
				foreach (Unit unit in this.Players[i].Units)
				{
					if (unit.UnitType != UnitTypeEnum.None && i != playerID && (allies.Contains(i) || (unit.VisibleByPlayer & others) != 0))
					{
						unit.VisibleByPlayer |= own;
					}
				}
			}

			ApplyView(this.Data.HumanPlayerID);
		}

		private static byte GetImprovements(GBitmap map, int x, int y) => (byte)((map.GetPixel(x, y + 100) & 0xf) | ((map.GetPixel(x, y + 150) & 0xf) << 4));

		private string GetTeamNames(int playerID)
		{
			string[] names = new[] { playerID }.Concat(GetAllies(playerID)).Select(GetLeaderName).ToArray();

			return (names.Length == 1) ? names[0] : string.Join(",\n", names.SkipLast(1)) + "\nand " + names[^1];
		}

		private void ShowAllies(int playerID)
		{
			int[] allies = GetAllies(playerID);

			if (allies.Length > 0 && this.Data.TurnCount == this.parent.Rules.StartTurn)
			{
				this.parent.News.F21_0000_0000_ShowNews(-1, $"You play together with\n{string.Join("\n", allies.Select(GetLeaderName))}.\nYou see the same world\nand win together.\n");
			}
		}
	}
}
