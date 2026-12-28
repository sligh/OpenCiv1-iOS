#if EXPANDED
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Avalonia.Media;
using OpenCiv1.Graphics;

namespace OpenCiv1
{
	/// <summary>
	/// The pictures of the additions, drawn by the scripts in tools. The original game shows 256 colours, which change
	/// with each screen, so a picture is fitted to the palette of the screen on which it appears
	/// </summary>
	public class ExpandedArt
	{
		/// <summary>From here on the numbers of pictures belong to the additions</summary>
		public const int FirstFileID = 1000;

		private static readonly string[] unitNames = { "archers", "pikemen", "explorer", "dragoons", "engineers", "destroyer", "alpine", "spy",
			"marines", "partisans", "fieldgun", "paratroopers", "helicopter", "missile", "stealthfighter", "stealthbomber" };
		private static readonly string[] advanceNames = { "warriorcode", "seafaring", "sanitation", "economics", "leadership", "refrigeration", "tactics", "espionage",
			"amphibious", "radio", "guerilla", "machinetools", "combined", "miniaturization", "stealth", "environmentalism" };
		private static readonly string[] buildingNames = { "harbour", "coastal", "sewer", "stock", "market", "police", "highways", "airport", "sam", "lab", "offshore", "solar" };
		private static readonly string[] wonderNames = { "marco", "suntzu", "richard", "leonardo", "smith", "eiffel", "liberty" };

		private record Picture(int Width, int Height, byte[] Colors, byte[] Points);

		private static readonly Dictionary<string, Picture> pictures = Load();

		private readonly OpenCiv1Game parent;
		private readonly Dictionary<string, GBitmap> fitted = new Dictionary<string, GBitmap>();

		public ExpandedArt(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		private static Dictionary<string, Picture> Load()
		{
			using Stream? file = typeof(ExpandedArt).Assembly.GetManifestResourceStream("OpenCiv1.ExpandedArt.bin");

			if (file == null)
				throw new Exception("The pictures of Civilization Expanded are missing");

			using BinaryReader reader = new BinaryReader(new ZLibStream(file, CompressionMode.Decompress));
			Dictionary<string, Picture> result = new Dictionary<string, Picture>();

			for (int count = reader.ReadByte(); count > 0; count--)
			{
				string name = reader.ReadString();
				int width = reader.ReadByte();
				int height = reader.ReadByte();
				byte[] colors = reader.ReadBytes(reader.ReadByte() * 3);

				result.Add(name, new Picture(width, height, colors, reader.ReadBytes(width * height)));
			}

			return result;
		}

		/// <summary>
		/// The picture of a unit on the map. The colours 10 and 2 become those of the player, like in the original
		/// </summary>
		public int CreateUnitBitmap(int unitType, byte color, byte darkColor)
		{
			Picture picture = pictures["map " + unitNames[unitType - Limits.OriginalUnits]];
			GBitmap bitmap = new GBitmap(picture.Width, picture.Height);

			this.parent.Graphics.Screens.GetValueByKey(1).CopyPalette(bitmap);

			for (int i = 0; i < picture.Points.Length; i++)
			{
				byte point = picture.Points[i];

				point = point switch
				{
					10 => color,
					2 => darkColor,
					15 when color == 15 => 11,
					7 when color == 7 => 3,
					_ => point
				};

				bitmap.SetPixel(i % picture.Width, i / picture.Width, point);
			}

			return this.parent.Graphics.BitmapToBitmap(bitmap, 0, 0, picture.Width, picture.Height);
		}

		public void DrawAdvance(int fileID, int xCenter, int yCenter) => DrawCentered("advance " + advanceNames[fileID - FirstFileID], "ICONPG1.PAL", 86, xCenter, yCenter);

		public void DrawUnit(int fileID, int xCenter, int yCenter) => DrawCentered("unit " + unitNames[fileID - FirstFileID], "ICONPGA.PAL", 86, xCenter, yCenter);

		private void DrawCentered(string name, string palette, int firstColor, int xCenter, int yCenter)
		{
			GBitmap bitmap = GetFitted(name, palette, firstColor);

			// Too wide for the left side: both sides are cut off equally
			int cut = Math.Max(0, bitmap.Width / 2 - xCenter);

			this.parent.Graphics.Screens.GetValueByKey(this.parent.Var_aa_Screen0_Rectangle.ScreenID).DrawBitmap(
				xCenter - (bitmap.Width / 2) + cut, yCenter - (bitmap.Height / 2), bitmap, new GRectangle(cut, 0, bitmap.Width - (cut * 2), bitmap.Height), true);
		}

		/// <param name="building">The number of the improvement, from the first new building on</param>
		public GBitmap GetBuilding(int building) => GetFitted("building " + buildingNames[building - Limits.OriginalBuildings - 1], "HILL.PAL", 16);

		/// <param name="wonder">The number of the wonder, from the first new one on</param>
		public GBitmap GetWonder(int wonder) => GetFitted("building " + wonderNames[wonder - Limits.OriginalWonders - 1], "HILL.PAL", 16);

		/// <summary>
		/// The small picture in the lists of the city screen and of the reports
		/// </summary>
		/// <param name="improvement">The number of the production: a building, or a wonder after all improvements</param>
		public void DrawListPicture(int improvement, int x, int y)
		{
			string name = improvement > Limits.Improvements ?
				wonderNames[improvement - Limits.Improvements - Limits.OriginalWonders - 1] : buildingNames[improvement - Limits.OriginalBuildings - 1];

			this.parent.Graphics.DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, x, y, GetFitted("list " + name, "SP256.PAL", 16));
		}

		/// <summary>
		/// The picture with the nearest colours of a palette of the original game
		/// </summary>
		/// <param name="firstColor">The colours before it are changed by the screens</param>
		private GBitmap GetFitted(string name, string palette, int firstColor)
		{
			lock (this.fitted)
			{
				if (this.fitted.TryGetValue(name, out GBitmap? bitmap))
					return bitmap;

				Picture picture = pictures[name];
				byte[] colors;

				this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, palette, out colors);

				byte[] numbers = new byte[(picture.Colors.Length / 3) + 1];

				for (int i = 1; i < numbers.Length; i++)
				{
					numbers[i] = FindColor(picture.Colors[(i - 1) * 3], picture.Colors[((i - 1) * 3) + 1], picture.Colors[((i - 1) * 3) + 2], colors, firstColor, palette);
				}

				bitmap = new GBitmap(picture.Width, picture.Height);

				for (int i = 0; i < picture.Points.Length; i++)
				{
					bitmap.SetPixel(i % picture.Width, i / picture.Width, numbers[picture.Points[i]]);
				}

				this.fitted.Add(name, bitmap);

				return bitmap;
			}
		}

		private static byte FindColor(int red, int green, int blue, byte[] palette, int firstColor, string paletteName)
		{
			// The sky behind the small pictures
			if (paletteName == "SP256.PAL" && red is > 78 and < 92 && green > 250 && blue > 250)
				return 11;

			int best = 5;
			int bestDistance = int.MaxValue;
			int start = palette[4];
			int end = palette[5];

			for (int i = Math.Max(firstColor, start); i <= end; i++)
			{
				// These colours move: the water
				if ((paletteName == "HILL.PAL" && i >= 64 && i <= 79) || (paletteName == "SP256.PAL" && i >= 96 && i <= 127))
					continue;

				Color color = GBitmap.Color18ToColor(palette[6 + ((i - start) * 3)], palette[7 + ((i - start) * 3)], palette[8 + ((i - start) * 3)]);

				// Places without a colour are pink
				if (color.R > 230 && color.G < 100 && color.B > 230)
					continue;

				int middle = (red + color.R) / 2;
				int dRed = red - color.R;
				int dGreen = green - color.G;
				int dBlue = blue - color.B;
				int distance = (((512 + middle) * dRed * dRed) >> 8) + (4 * dGreen * dGreen) + (((767 - middle) * dBlue * dBlue) >> 8);

				if (distance < bestDistance)
				{
					bestDistance = distance;
					best = i;
				}
			}

			return (byte)best;
		}
	}
}
#endif
