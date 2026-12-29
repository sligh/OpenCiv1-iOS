using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenCiv1.Enhancements;
using OpenCiv1.Graphics;
using System.Runtime.InteropServices;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The start screen, shows a card for each part of the app
	/// </summary>
	public class LauncherView : UserControl
	{
		private const string Title = Limits.Expanded ? "Civilization Expanded" : "OpenCiv1";

		private static readonly IBrush cardBrush = new SolidColorBrush(Color.FromRgb(36, 36, 42));
		private static readonly IBrush pictureBrush = new SolidColorBrush(Color.FromRgb(24, 40, 64));
		private static readonly IBrush textBrush = new SolidColorBrush(Color.FromRgb(190, 190, 200));

		private readonly List<(Image Image, string FileName, PixelRect Area)> pictures = new();
		private readonly Button soundButton = CreateButton();
		private readonly Button enhancementsButton = CreateButton();
#if EXPANDED
		private readonly Button lengthButton = CreateButton();
		private readonly Button worldButton = CreateButton();
#endif

		public LauncherView(Action startGame, Action openMultiplayer, Action openEditor, Action openScenarios, Action openResearch, Action openEnhancements, Action? openOtherGame = null)
		{
			this.Background = new SolidColorBrush(Color.FromRgb(14, 14, 18));

			UniformGrid cards = new() { Columns = 3 };
#if EXPANDED
			cards.Children.Add(CreateCard(Title, "Start a new game, resume or load a saved game.", "DISCOVR2.PIC", new PixelRect(0, 0, 320, 200), "Play", startGame));
#else
			cards.Children.Add(CreateCard("OpenCiv1", "Start a new game, resume or load a saved game.", "LOGO.PIC", new PixelRect(0, 0, 320, 200), "Play", startGame));

			if (openOtherGame != null)
			{
				cards.Children.Add(CreateCard("Civilization Expanded", "16 more advances, 16 units, 12 buildings and 7 wonders, and games of three lengths. With its own saved games.", "DISCOVR2.PIC", new PixelRect(0, 0, 320, 200), "Open", openOtherGame));
			}
#endif

			cards.Children.Add(CreateCard("Multiplayer", "Play with others on this device or online.", "KING05.PIC", new PixelRect(182, 104, 136, 85), "Open", openMultiplayer));
			cards.Children.Add(CreateCard("Map & Save Editor", "Edit maps and saved games.", "MAP.PIC", new PixelRect(0, 0, 80, 50), "Open", openEditor));
			cards.Children.Add(CreateCard("Scenarios & Saves", "Play a scenario or continue a saved game.", "CUSTOM.PIC", new PixelRect(0, 0, 160, 100), "Open", openScenarios));
			cards.Children.Add(CreateCard("Advances", "Find the quickest way to an advance and save plans.", "DISCOVR1.PIC", new PixelRect(0, 0, 320, 200), "Open", openResearch));
#if EXPANDED

			if (openOtherGame != null)
			{
				cards.Children.Add(CreateCard("Back to the original", "Civilization as it was in 1991, with your other saved games.", "LOGO.PIC", new PixelRect(0, 0, 320, 200), "Open", openOtherGame));
			}
#endif

			StackPanel content = new()
			{
				MaxWidth = 1120,
				Margin = new Thickness(16, 32),
				Spacing = 20,
				VerticalAlignment = VerticalAlignment.Center,
				Children =
				{
					new TextBlock { Text = Title, FontSize = 34, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center },
					cards,
					new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Children = { this.soundButton, this.enhancementsButton } }
				}
			};

			this.Content = new ScrollViewer { Content = content };

			// Side by side on iPad, below each other where the screen is narrow
			this.SizeChanged += (_, e) =>
			{
				cards.Columns = (e.NewSize.Width >= 700) ? 3 : (e.NewSize.Width >= 600) ? 2 : 1;
				// Two rows fit on an iPad in landscape
				content.MaxWidth = (cards.Columns == 3) ? 960 : (cards.Columns == 2) ? 720 : 420;
			};

			this.soundButton.Click += (_, _) => { SoundOutput.Enabled = !SoundOutput.Enabled; ShowSoundSetting(); };
			this.enhancementsButton.Click += (_, _) => openEnhancements();
#if EXPANDED
			(this.soundButton.Parent as Panel)?.Children.Insert(0, this.lengthButton);
			this.lengthButton.Click += (_, _) =>
			{
				GameRules rules = GameRules.LoadForNewGames();

				rules.Length = rules.Length switch { GameLength.Short => GameLength.Standard, GameLength.Standard => GameLength.Long, _ => GameLength.Short };
				rules.SaveForNewGames();
				ShowSoundSetting();
			};
			(this.soundButton.Parent as Panel)?.Children.Insert(1, this.worldButton);
			this.worldButton.Click += (_, _) =>
			{
				GameRules rules = GameRules.LoadForNewGames();

				// Normal, normal with open poles, large
				(rules.LargeWorld, rules.OpenPoles) = rules.LargeWorld ? (false, null) : rules.World.OpenPoles ? (true, (bool?)null) : (false, true);
				rules.SaveForNewGames();
				ShowSoundSetting();
			};
#endif
			ShowSoundSetting();
			LoadPictures();
		}

		private static Button CreateButton() => new() { Margin = new Thickness(6), MinHeight = 44, MinWidth = 130, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(10), FontSize = 16 };

		/// <summary>
		/// The settings can also be changed in the game
		/// </summary>
		public void ShowSoundSetting()
		{
			int count = EnhancementSettings.All.Count(info => EnhancementSettings.IsOn(info.Enhancement));

			this.soundButton.Content = SoundOutput.Enabled ? "Sound: on" : "Sound: off";
			GameRules newGames = GameRules.LoadForNewGames();
#if EXPANDED
			this.lengthButton.Content = newGames.Length switch { GameLength.Short => "New games: short, 325 turns", GameLength.Long => "New games: long, 975 turns", _ => "New games: standard, 650 turns" };
			this.worldButton.Content = newGames.LargeWorld ? "World: large, 160 x 100" : newGames.World.OpenPoles ? "World: normal, open poles" : "World: normal, 80 x 50";
			// They have their own buttons
			newGames.Length = GameLength.Standard;
#endif
			bool rules = !newGames.IsOriginal();

			this.enhancementsButton.Content = (count == 0) ? (rules ? "Enhancements: house rules" : "Enhancements: off") : $"Enhancements: {count} on" + (rules ? ", house rules" : "");
		}

		/// <summary>
		/// Loads the pictures that are not loaded yet, the game files could be imported in the meantime
		/// </summary>
		public void LoadPictures()
		{
			foreach ((Image image, string fileName, PixelRect area) in this.pictures)
			{
				image.Source ??= LoadPicture(OpenCiv1Game.ResourcePath + fileName, area);
			}
		}

		/// <param name="pictureArea">The part of the picture to show, should have the same shape as the game screen</param>
		/// <param name="action">Null if this part of the app doesn't exist yet</param>
		private Control CreateCard(string title, string description, string pictureFileName, PixelRect pictureArea, string actionText, Action? action)
		{
			bool available = action != null;

			Image image = new() { Stretch = Stretch.UniformToFill };
			RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
			this.pictures.Add((image, pictureFileName, pictureArea));

			StackPanel text = new()
			{
				Margin = new Thickness(16, 14),
				Spacing = 6,
				Children =
				{
					new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap },
					new TextBlock { Text = description, FontSize = 15, Foreground = textBrush, TextWrapping = TextWrapping.Wrap },
					new TextBlock { Text = actionText, FontSize = 15, FontWeight = FontWeight.SemiBold,
						Foreground = available ? new SolidColorBrush(Color.FromRgb(110, 175, 255)) : textBrush }
				}
			};

			// The same shape as the game screen
			Viewbox picture = new() { Child = new Border { Width = 320, Height = 200, Background = pictureBrush, ClipToBounds = true, Child = image } };
			DockPanel.SetDock(picture, Dock.Top);

			Button card = new()
			{
				Content = new DockPanel { Children = { picture, text } },
				Background = cardBrush,
				Padding = new Thickness(0),
				Margin = new Thickness(8),
				CornerRadius = new CornerRadius(16),
				ClipToBounds = true,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Stretch,
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				VerticalContentAlignment = VerticalAlignment.Top,
				IsEnabled = available,
				Opacity = available ? 1 : 0.5
			};

			AutomationProperties.SetName(card, available ? title : $"{title}, coming later");
			card.Click += (_, _) => action?.Invoke();

			return card;
		}

		private static WriteableBitmap? LoadPicture(string path, PixelRect area)
		{
			try
			{
				GBitmap? source = File.Exists(path) ? GBitmap.FromPICFile(path, true) : null;

				if (source == null || area.Right > source.Width || area.Bottom > source.Height)
					return null;

				int[] pixels = new int[area.Width * area.Height];

				for (int i = 0; i < pixels.Length; i++)
				{
					pixels[i] = (int)(source.Palette[source.GetPixel(area.X + (i % area.Width), area.Y + (i / area.Width))].ToUInt32() | 0xff000000);
				}

				WriteableBitmap bitmap = new(area.Size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

				using (ILockedFramebuffer buffer = bitmap.Lock())
				{
					for (int y = 0; y < area.Height; y++)
					{
						Marshal.Copy(pixels, y * area.Width, buffer.Address + (y * buffer.RowBytes), area.Width);
					}
				}

				return bitmap;
			}
			catch (Exception e)
			{
				// The card also works without a picture
				Console.WriteLine($"{path}: {e.Message}");
				return null;
			}
		}
	}
}
