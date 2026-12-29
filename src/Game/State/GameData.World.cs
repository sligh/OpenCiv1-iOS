using OpenCiv1.Graphics;

namespace OpenCiv1
{
	/// <summary>
	/// The size of the world belongs to the game, so games with different sizes can be open at the same time.
	/// The original always has 80 x 50 cells and closed poles
	/// </summary>
	public partial class GameData
	{
		public const int NormalWidth = 80, NormalHeight = 50, NormalCityCount = 128;

#if EXPANDED
		public const int LargeWidth = 160, LargeHeight = 100;
		/// <summary>The files have one byte for the number of a city, and 255 is none</summary>
		public const int LargeCityCount = 250;

		public int MapWidth { get; private set; } = NormalWidth;
		public int MapHeight { get; private set; } = NormalHeight;
		/// <summary>Whoever leaves the map at the top or the bottom comes back at the same edge, half around the world</summary>
		public bool OpenPoles { get; private set; } = false;

		/// <summary>
		/// Has to be called before the map and the cities are filled
		/// </summary>
		public void SetWorld(int width, int height, bool openPoles)
		{
			this.OpenPoles = openPoles;

			if (width == this.MapWidth && height == this.MapHeight)
				return;

			this.MapWidth = width;
			this.MapHeight = height;
			this.MapVisibility = new ushort[width, height];

			// The map of a saved game has already been read
			if (this.Map.Width != width * 4 || this.Map.Height != height * 4)
			{
				this.Map = new GBitmap(width * 4, height * 4) { Visible = this.Map.Visible };
			}

			this.Cities = Enumerable.Range(0, (width > NormalWidth) ? LargeCityCount : NormalCityCount).Select(i => new City(i)).ToArray();
		}
#else
		public int MapWidth => NormalWidth;
		public int MapHeight => NormalHeight;
		public bool OpenPoles => false;
#endif

		/// <summary>Marks a wonder that was destroyed with its city</summary>
		public short DestroyedWonderCityID => (short)this.Cities.Length;

		public bool IsLargeWorld => this.MapWidth > NormalWidth;
	}
}
