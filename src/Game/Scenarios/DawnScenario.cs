namespace OpenCiv1.Scenarios
{
	public class DawnScenario : Scenario
	{
		public override string Name => "Dawn of Civilization";
		public override string Summary => "The real world, 4000 BC. Every nation starts in its historical home.";
		public override string Description => "Seven peoples settle down where history has placed them: the Egyptians at the Nile, the Chinese between their great rivers, the Aztecs far away from everybody else. " +
			"Europe is crowded, America is empty. Each nation has two settlers and a militia.";
		public override int Turn => 0;
		public override IReadOnlyList<ScenarioNation> Nations => OriginalNations;

		protected override string Map => ScenarioMaps.World;

		protected override void Build(ScenarioBuilder builder)
		{
			string[] names = builder.Document.Game.GameData.Nations.Select(nation => nation.Nation).ToArray();

			foreach (ScenarioNation nation in builder.Nations)
			{
				builder.Units(nation.PlayerID, ScenarioMaps.WorldPlaces[names[nation.NationalityID]], UnitTypeEnum.Settler, UnitTypeEnum.Settler, UnitTypeEnum.Militia);
			}
		}
	}

	public class IslandsScenario : Scenario
	{
		public override string Name => "Two Islands";
		public override string Summary => "A fair duel: two civilizations on two identical islands.";
		public override string Description => "Two islands with exactly the same terrain, resources and huts, and a strait between them. Nobody else is in the way. " +
			"Grow in peace first, but be the first one with a fleet. Good for a quick game between two people.";
		public override int Turn => 0;
		public override IReadOnlyList<ScenarioNation> Nations => OriginalNations;
		public override int CivilizationCount => 2;

		protected override string Map => ScenarioMaps.Islands;

		protected override void Build(ScenarioBuilder builder)
		{
			// Nobody has to be the one in the west because of the nation
			(int, int)[] places = new[] { ScenarioMaps.IslandsPlaces["West"], ScenarioMaps.IslandsPlaces["East"] }.OrderBy(_ => builder.Random.Next()).ToArray();

			for (int i = 0; i < places.Length; i++)
			{
				builder.Units(builder.Nations[i].PlayerID, places[i], UnitTypeEnum.Settler, UnitTypeEnum.Settler, UnitTypeEnum.Militia);
			}
		}
	}
}
