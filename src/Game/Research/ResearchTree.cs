namespace OpenCiv1.Research
{
	/// <summary>
	/// What the advances need and what they are good for, from the definitions of the game
	/// </summary>
	public class ResearchTree
	{
		// Without the future technologies
		public const int Count = Limits.Technologies;

		private readonly GameData data = new();
		private readonly int[][] required = new int[Count][];
		private readonly int[][] leadsTo = new int[Count][];
		private readonly UInt128[] closures = new UInt128[Count];

		/// <summary>The longest way to this advance, also its column on the map</summary>
		public readonly int[] Columns = new int[Count];

		/// <summary>The position in the column, 0 is the middle</summary>
		public readonly double[] Rows = new double[Count];

		public static readonly ResearchTree Instance = new();

		private ResearchTree()
		{
			for (int i = 0; i < Count; i++)
			{
				TechnologyAdvanceDefinition definition = this.data.TechnologyAdvances[i];

				this.required[i] = new[] { (int)definition.RequiresTechnologyAdvance1, (int)definition.RequiresTechnologyAdvance2 }.Where(item => item is >= 0 and < Count).Distinct().ToArray();
			}

			for (int i = 0; i < Count; i++)
			{
				this.leadsTo[i] = Enumerable.Range(0, Count).Where(item => this.required[item].Contains(i)).ToArray();
				this.closures[i] = CreateClosure(i);
				this.Columns[i] = GetDepth(i);
			}

			ArrangeRows();
		}

		private UInt128 CreateClosure(int technology) =>
			this.required[technology].Aggregate(Bit(technology), (set, item) => set | CreateClosure(item));

		private int GetDepth(int technology) =>
			(this.required[technology].Length == 0) ? 0 : this.required[technology].Max(GetDepth) + 1;

		/// <summary>
		/// Puts connected advances near each other, so fewer lines cross
		/// </summary>
		private void ArrangeRows()
		{
			int[][] columns = Enumerable.Range(0, this.Columns.Max() + 1).Select(column => Enumerable.Range(0, Count).Where(i => this.Columns[i] == column).ToArray()).ToArray();

			void Place(int[] column)
			{
				for (int i = 0; i < column.Length; i++)
				{
					this.Rows[column[i]] = i - ((column.Length - 1) / 2.0);
				}
			}

			foreach (int[] column in columns)
			{
				Place(column);
			}

			for (int pass = 0; pass < 24; pass++)
			{
				foreach (int[] column in (pass % 2 == 0) ? columns : columns.Reverse())
				{
					double[] wanted = column.Select(i =>
					{
						int[] neighbors = this.required[i].Concat(this.leadsTo[i]).ToArray();
						return (neighbors.Length == 0) ? this.Rows[i] : neighbors.Average(item => this.Rows[item]);
					}).ToArray();

					Array.Sort(wanted, column);
					Place(column);
				}
			}
		}

		public static UInt128 Bit(int technology) => UInt128.One << technology;

		public static bool Contains(UInt128 set, int technology) => (set & Bit(technology)) != 0;

		public static IEnumerable<int> List(UInt128 set) => Enumerable.Range(0, Count).Where(i => Contains(set, i));

		public string GetName(int technology) => this.data.TechnologyAdvances[technology].Name;

		public IReadOnlyList<int> GetRequired(int technology) => this.required[technology];

		public IReadOnlyList<int> GetLeadsTo(int technology) => this.leadsTo[technology];

		/// <summary>This advance with everything it needs</summary>
		public UInt128 GetClosure(int technology) => this.closures[technology];

		public bool IsAvailable(UInt128 known, int technology) => !Contains(known, technology) && this.required[technology].All(item => Contains(known, item));

		#region Use
		public IEnumerable<string> GetUnits(int technology) => this.data.Units.Where(unit => (int)unit.RequiredTechnology == technology).Select(unit => unit.Name);

		public IEnumerable<string> GetBuildings(int technology) => Enumerable.Range(1, Limits.Improvements).Select(i => this.data.GetImprovementType(i)).Where(item => (int)item.RequiredDiscovery == technology).Select(item => item.Name);

		public IEnumerable<string> GetWonders(int technology) => this.data.Wonders.Skip(1).Where(item => (int)item.RequiredDiscovery == technology).Select(item => item.Name);

		public static IEnumerable<string> GetGovernments(int technology) => (TechnologyAdvanceEnum)technology switch
		{
			TechnologyAdvanceEnum.Monarchy => new[] { "Monarchy" },
			TechnologyAdvanceEnum.Communism => new[] { "Communism" },
			TechnologyAdvanceEnum.TheRepublic => new[] { "Republic" },
			TechnologyAdvanceEnum.Democracy => new[] { "Democracy" },
			_ => Array.Empty<string>()
		};

		/// <summary>The rules of the game which ask for an advance directly</summary>
		public static string GetEffect(int technology) => (TechnologyAdvanceEnum)technology switch
		{
			TechnologyAdvanceEnum.Railroad => "Settlers can build railroads.",
			TechnologyAdvanceEnum.BridgeBuilding => "Settlers can build roads across rivers.",
			TechnologyAdvanceEnum.Construction => "Settlers can build fortresses.",
			TechnologyAdvanceEnum.Mysticism => "Temples make more people content.",
			_ => ""
		};

		public IEnumerable<string> GetUnlocks(int technology) => GetGovernments(technology).Concat(GetUnits(technology)).Concat(GetBuildings(technology)).Concat(GetWonders(technology));

		/// <summary>Wonders that stop as soon as anybody has this advance</summary>
		public IEnumerable<string> GetCancelledWonders(int technology) => this.data.Wonders.Skip(1).Where(item => (int)item.ObsoletesAfterDiscovery == technology).Select(item => item.Name);

		/// <summary>Units that can't be built any more</summary>
		public IEnumerable<string> GetRetiredUnits(int technology) => this.data.Units.Where(unit => (int)unit.CancelTechnology == technology).Select(unit => unit.Name);
		#endregion
	}
}
