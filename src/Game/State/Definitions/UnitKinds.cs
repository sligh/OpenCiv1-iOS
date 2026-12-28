namespace OpenCiv1
{
	/// <summary>
	/// What a unit can do, where the original asks for a certain unit. In the original game each kind has only the original unit
	/// </summary>
	public static class UnitKinds
	{
#if EXPANDED
		/// <summary>Builds roads, irrigation, mines and fortresses</summary>
		public static bool IsSettler(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Settler or UnitTypeEnum.Engineers;
		public static bool IsDiplomat(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Diplomat or UnitTypeEnum.Spy;
		/// <summary>Costs nothing to support and starts no fights</summary>
		public static bool IsPeaceful(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Diplomat or UnitTypeEnum.Caravan or UnitTypeEnum.Spy or UnitTypeEnum.Explorer;
		/// <summary>Can walk past the units of others</summary>
		public static bool IgnoresZones(this UnitTypeEnum unitType) => unitType.IsPeaceful() || unitType == UnitTypeEnum.Partisans;
		public static bool IsFighter(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Fighter or UnitTypeEnum.StealthFighter;
		public static bool IsBomber(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Bomber or UnitTypeEnum.StealthBomber or UnitTypeEnum.Helicopter;
		public static bool CanPillage(this UnitTypeEnum unitType) => !unitType.IsPeaceful() && !unitType.IsFighter() && unitType != UnitTypeEnum.CruiseMissile;
		/// <summary>Besides those with an attack of 12, which the original asks for</summary>
		public static bool IgnoresWalls(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.StealthBomber or UnitTypeEnum.CruiseMissile;
		public static bool IsMounted(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Cavalry or UnitTypeEnum.Knights or UnitTypeEnum.Chariot or UnitTypeEnum.Dragoons;
		public static bool AttacksFromShips(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Marines;
		public static bool CrossesAnyTerrain(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Explorer or UnitTypeEnum.AlpineTroops;
		public static bool CanTakeCities(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Helicopter;
		public static bool CanFoundCities(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Settler;
		/// <summary>The work done in one turn</summary>
		public static short WorkSpeed(this UnitTypeEnum unitType) => (short)((unitType == UnitTypeEnum.Engineers) ? 2 : 1);
#else
		public static bool IsSettler(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Settler;
		public static bool IsDiplomat(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Diplomat;
		public static bool IsPeaceful(this UnitTypeEnum unitType) => unitType is UnitTypeEnum.Diplomat or UnitTypeEnum.Caravan;
		public static bool IgnoresZones(this UnitTypeEnum unitType) => unitType.IsPeaceful();
		public static bool IsFighter(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Fighter;
		public static bool IsBomber(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Bomber;
		public static bool CanPillage(this UnitTypeEnum unitType) => !unitType.IsPeaceful() && !unitType.IsFighter();
		public static bool IgnoresWalls(this UnitTypeEnum unitType) => false;
		public static bool AttacksFromShips(this UnitTypeEnum unitType) => false;
		public static bool CrossesAnyTerrain(this UnitTypeEnum unitType) => false;
		public static bool CanTakeCities(this UnitTypeEnum unitType) => false;
		public static bool CanFoundCities(this UnitTypeEnum unitType) => unitType == UnitTypeEnum.Settler;
		public static short WorkSpeed(this UnitTypeEnum unitType) => 1;
#endif
	}
}
