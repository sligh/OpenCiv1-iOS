#if EXPANDED
global using ImprovementBits = System.UInt64;
#else
global using ImprovementBits = System.UInt32;
#endif

namespace OpenCiv1
{
	/// <summary>
	/// How many things of each kind there are. Civilization Expanded is the same source, compiled a second time with EXPANDED.
	/// Without it these are the numbers of the original game
	/// </summary>
	public static class Limits
	{
#if EXPANDED
		public const bool Expanded = true;
		public const int Units = 44;
		/// <summary>The last building a city can have, the parts of the spaceship follow</summary>
		public const int Buildings = 33;
		public const int Wonders = 28;
		public const int Technologies = 83;
		public const int UnitBitmaps = 64;
		public const int LostUnits = Units;
		public const int UnitNameLength = 16;
#else
		public const bool Expanded = false;
		public const int Units = 28;
		/// <summary>The last building a city can have, the parts of the spaceship follow</summary>
		public const int Buildings = 21;
		public const int Wonders = 21;
		public const int Technologies = 67;
		public const int UnitBitmaps = 32;
		/// <summary>The original leaves out the caravans</summary>
		public const int LostUnits = 27;
		public const int UnitNameLength = 12;
#endif

		/// <summary>Buildings and parts of the spaceship. The wonders follow after them</summary>
		public const int Improvements = Buildings + 3;
		/// <summary>With the five places for the future technologies</summary>
		public const int AllTechnologies = Technologies + 5;
		public const int TechnologyFlags = (AllTechnologies + 15) / 16;

		// The numbers in the files of the original game
		public const int OriginalUnits = 28;
		public const int OriginalBuildings = 21;
		public const int OriginalWonders = 21;
		public const int OriginalTechnologies = 67;
		public const int OriginalAllTechnologies = 72;
	}
}
