using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using System.Runtime.InteropServices;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Shows the history of a game on the map, and sends it as a GIF
	/// </summary>
	public class FilmPlayer : UserControl
	{
		private static GFont? font = null;

		private readonly List<(byte[] Pixels, int Time)> pictures = new();
		private readonly WriteableBitmap bitmap = new(new PixelSize(MapFilm.Width, MapFilm.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
		private readonly Image image;
		private readonly Slider position;
		private readonly Button playButton;
		private readonly DispatcherTimer timer = new();
		private int index = 0;
		private bool playing = false;

		public FilmPlayer(MapFilm film)
		{
			film.Draw(GetFont(), (pixels, time) => this.pictures.Add((pixels, time)));

			this.image = new() { Source = this.bitmap, Stretch = Avalonia.Media.Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
			AutomationProperties.SetName(this.image, "Film");
			// The original pixels, not smooth
			Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(this.image, BitmapInterpolationMode.None);

			this.position = new() { Minimum = 0, Maximum = this.pictures.Count - 1, Margin = new Thickness(4, 0) };
			AutomationProperties.SetName(this.position, "Time");
			this.position.ValueChanged += (_, e) =>
			{
				int value = (int)Math.Round(e.NewValue);

				// The player moved it
				if (value != this.index)
				{
					Play(false);
					Show(value);
				}
			};

			this.playButton = EditorUi.Button("Pause", () =>
			{
				if (!this.playing && this.index == this.pictures.Count - 1)
				{
					Show(0);
				}

				Play(!this.playing);
			}, EditorUi.AccentBrush);

			this.Content = new StackPanel
			{
				Spacing = 6,
				Children =
				{
					this.image,
					this.position,
					EditorUi.Row(this.playButton, EditorUi.Button("Share", () => Sharing.Send("Civilization film.gif", film.CreateGif(GetFont()))))
				}
			};

			this.timer.Tick += (_, _) => Next();
			this.AttachedToVisualTree += (_, _) => Play(true);
			this.DetachedFromVisualTree += (_, _) => Play(false);
			Show(0);
		}

		/// <summary>
		/// The font of the game, from the files of the player
		/// </summary>
		private static GFont GetFont() => font ??= EditorDocument.NewMap("").Game.Graphics.GetFont(1);

		private void Play(bool play)
		{
			this.playing = play;
			this.playButton.Content = play ? "Pause" : "Play";
			AutomationProperties.SetName(this.playButton, play ? "Pause" : "Play");
			this.timer.Stop();

			if (play)
			{
				this.timer.Interval = TimeSpan.FromMilliseconds(this.pictures[this.index].Time * 10);
				this.timer.Start();
			}
		}

		/// <summary>Called by the timer, and by the tests</summary>
		public void Next()
		{
			Show(Math.Min(this.index + 1, this.pictures.Count - 1));
			// The long time of the last picture is only for the GIF, which starts again
			Play(this.index < this.pictures.Count - 1);
		}

		private void Show(int newIndex)
		{
			this.index = newIndex;
			this.position.Value = newIndex;

			int[] row = new int[MapFilm.Width];
			byte[] pixels = this.pictures[newIndex].Pixels;

			using (ILockedFramebuffer buffer = this.bitmap.Lock())
			{
				for (int y = 0; y < MapFilm.Height; y++)
				{
					for (int x = 0; x < MapFilm.Width; x++)
					{
						row[x] = MapFilm.Colors[pixels[(y * MapFilm.Width) + x]] | unchecked((int)0xff000000);
					}

					Marshal.Copy(row, 0, buffer.Address + (y * buffer.RowBytes), MapFilm.Width);
				}
			}

			this.image.InvalidateVisual();
		}
	}
}
