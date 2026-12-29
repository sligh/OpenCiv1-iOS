namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// What a city builds next, after its current production. The numbers are the ones of City.CurrentProductionID
	/// </summary>
	public class BuildQueue
	{
		public int CityID { get; set; }
		// Another city can get the same ID later
		public int PlayerID { get; set; }
		public int X { get; set; }
		public int Y { get; set; }
		public List<int> Items { get; set; } = new();
	}

	/// <param name="ID">The number of City.CurrentProductionID</param>
	/// <param name="Turns">With the shields the city makes now, 0 if it makes none</param>
	public record BuildItem(int ID, string Name, int Turns)
	{
		public bool IsUnit => this.ID >= 0;
		public bool IsWonder => this.ID < -Limits.Improvements;
	}

	/// <param name="Choices">Everything the player can add, also what gets possible with the items before</param>
	public record QueuePage(int CityID, string CityName, BuildItem Current, IReadOnlyList<BuildItem> Items, IReadOnlyList<BuildItem> Choices);

	/// <summary>
	/// The build queues of all cities. Only used on the game thread
	/// </summary>
	public class BuildQueues
	{
		public const int MaximumLength = 20;

		private readonly OpenCiv1Game parent;
		private readonly Dictionary<int, BuildQueue> queues = new();

		public BuildQueues(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		public List<BuildQueue> GetAll() => this.queues.Values.Where(IsCurrent).OrderBy(queue => queue.CityID).ToList();

		/// <param name="list">From a file, so nothing in it is trusted</param>
		public void SetAll(List<BuildQueue>? list)
		{
			this.queues.Clear();

			foreach (BuildQueue queue in list ?? new())
			{
				if (queue?.Items != null && queue.CityID >= 0 && queue.CityID < this.parent.GameData.Cities.Length)
				{
					queue.Items = queue.Items.Where(IsProduct).Take(MaximumLength).ToList();

					if (IsCurrent(queue))
					{
						this.queues[queue.CityID] = queue;
					}
				}
			}
		}

		private static bool IsProduct(int item) => item is >= -Limits.Improvements - Limits.Wonders and < Limits.Units;

		private bool IsCurrent(BuildQueue queue)
		{
			City city = this.parent.GameData.Cities[queue.CityID];

			return queue.Items.Count > 0 && city.Status != CityStatusEnum.Invalid && city.PlayerID == queue.PlayerID && city.Position.X == queue.X && city.Position.Y == queue.Y;
		}

		public IReadOnlyList<int> Get(int cityID) => (this.queues.TryGetValue(cityID, out BuildQueue? queue) && IsCurrent(queue)) ? queue.Items : Array.Empty<int>();

		public void Set(int cityID, IEnumerable<int> items)
		{
			City city = this.parent.GameData.Cities[cityID];
			BuildQueue queue = new() { CityID = cityID, PlayerID = city.PlayerID, X = city.Position.X, Y = city.Position.Y, Items = items.Where(IsProduct).Take(MaximumLength).ToList() };

			this.queues.Remove(cityID);

			if (queue.Items.Count > 0)
			{
				this.queues.Add(cityID, queue);
			}
		}

		public void Clear(int cityID) => this.queues.Remove(cityID);

		/// <summary>
		/// Called when a city of the player has finished its production, or when it can't be built any more
		/// </summary>
		/// <returns>True if the city now builds the next item</returns>
		public bool Advance(int cityID)
		{
			if (!EnhancementSettings.IsOn(Enhancement.BuildQueue) || Get(cityID).Count == 0)
				return false;

			City city = this.parent.GameData.Cities[cityID];
			List<int> items = Get(cityID).ToList();
			int[] possible = GetPossible(cityID, Array.Empty<int>());
			List<string> skipped = new();
			int? next = null;

			while (next == null && items.Count > 0)
			{
				if (possible.Contains(items[0]))
				{
					next = items[0];
				}
				else
				{
					skipped.Add(GetName(items[0]));
				}

				items.RemoveAt(0);
			}

			Set(cityID, items);

			if (skipped.Count > 0)
			{
				this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.DomesticAdvisorReport;
				this.parent.MenuBoxDialog.ShowDialog($"{this.parent.Actions.F0_2459_08c6_GetCityName(cityID)} can't build\n{string.Join(",\n", skipped)}\nany more.\n", 80, 80);
			}

			if (next == null)
				return false;

			short[] inProduction = this.parent.GameData.Players[city.PlayerID].UnitsInProduction;

			if (city.CurrentProductionID >= 0)
			{
				inProduction[city.CurrentProductionID]--;
			}

			city.CurrentProductionID = (sbyte)next.Value;

			if (city.CurrentProductionID >= 0)
			{
				inProduction[city.CurrentProductionID]++;
			}

			return true;
		}

		private string GetName(int item) => (item >= 0) ? this.parent.GameData.Units[item].Name : this.parent.GameData.GetImprovementType(-item).Name;

		/// <summary>
		/// The same list as in the menu of the game
		/// </summary>
		/// <param name="before">The city will have these improvements already</param>
		private int[] GetPossible(int cityID, IEnumerable<int> before)
		{
			City city = this.parent.GameData.Cities[cityID];
			ImprovementBits improvements = city.ImprovementFlags;

			foreach (int item in before.Where(item => item is <= -2 and >= -Limits.Buildings))
			{
				city.AddImprovement(City.BitToImprovementEnum(-item - 1));
			}

			try
			{
				return Assistant.Look(this.parent, city, () => this.parent.CityWorker.GetProductionChoices(city.PlayerID, cityID));
			}
			finally
			{
				city.ImprovementFlags = improvements;
			}
		}

		public QueuePage GetPage(int cityID)
		{
			City city = this.parent.GameData.Cities[cityID];
			IReadOnlyList<int> items = Get(cityID);
			int[] before = items.Append(city.CurrentProductionID).ToArray();
			int[] choices = GetPossible(cityID, before)
				// Only units can be built again
				.Where(item => item >= 0 || !before.Contains(item) || item is < -Limits.Buildings and >= -Limits.Improvements).ToArray();
			int shields = Assistant.Look(this.parent, city, () =>
			{
				this.parent.CityWorker.F0_1d12_0045_ProcessCityState(cityID, -1);
				return this.parent.CityWorker.ProductionResources - this.parent.Var_d2f6;
			});

			BuildItem Create(int item, int available)
			{
				int cost = 10 * ((item >= 0) ? this.parent.GameData.Units[item].Cost : this.parent.GameData.GetImprovementType(-item).Cost);

				return new(item, GetName(item), (shields <= 0) ? 0 : Math.Max(1, (cost - available + shields - 1) / shields));
			}

			return new(cityID, this.parent.Actions.F0_2459_08c6_GetCityName(cityID).TrimEnd('\0', ' '), Create(city.CurrentProductionID, city.ShieldsCount),
				items.Select(item => Create(item, 0)).ToArray(), choices.Select(item => Create(item, 0)).ToArray());
		}
	}
}
