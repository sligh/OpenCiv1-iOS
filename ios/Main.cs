extern alias expanded;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.iOS;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Foundation;
using OpenCiv1.Enhancements;
using OpenCiv1.UI;
using UIKit;

namespace OpenCiv1
{
	public static class Program
	{
		public static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
	}

	[Register("AppDelegate")]
	public class AppDelegate : AvaloniaAppDelegate<App>
	{
		protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
	}

	/// <summary>
	/// Shows the original game or Civilization Expanded. They are two copies of the same source, each with its own rules, numbers and files,
	/// so nothing in Expanded can change the original
	/// </summary>
	public class GameHost : ContentControl
	{
		private readonly GameView original;
		private expanded::OpenCiv1.UI.GameView? expandedGame = null;

		public GameHost()
		{
			this.HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
			this.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
			this.original = new GameView(ShowExpanded, SendToExpanded);
			this.Content = this.original;

			// iOS asks for both games at once
			TurnNotifications.OtherWaits = expanded::OpenCiv1.UI.TurnNotifications.Waits;
			TurnNotifications.CheckOther = expanded::OpenCiv1.UI.TurnNotifications.NotifyAsync;
			expanded::OpenCiv1.UI.TurnNotifications.ScheduleOther = TurnNotifications.Schedule;
		}

		private void ShowExpanded()
		{
			// Only when it's needed, the app starts as fast as before
			this.expandedGame ??= new(() => this.Content = this.original);
			this.Content = this.expandedGame;
		}

		private void SendToExpanded(string path)
		{
			string folder = Path.Combine(expanded::OpenCiv1.OpenCiv1Game.MainPath, "Received");

			Directory.CreateDirectory(folder);
			File.Move(path, Path.Combine(folder, Path.GetFileName(path)), true);
			// It looks for received files when it appears
			ShowExpanded();
		}

		public void OnBackground()
		{
			if (this.Content == this.expandedGame && this.expandedGame != null)
			{
				this.expandedGame.OnBackground();
			}
			else
			{
				this.original.OnBackground();
			}
		}

		public void OnForeground()
		{
			if (this.Content == this.expandedGame && this.expandedGame != null)
			{
				this.expandedGame.OnForeground();
			}
			else
			{
				this.original.OnForeground();
			}
		}

		public void Receive(IEnumerable<Avalonia.Platform.Storage.IStorageItem> items)
		{
			if (this.Content == this.expandedGame && this.expandedGame != null)
			{
				this.expandedGame.Receive(items);
			}
			else
			{
				this.original.Receive(items);
			}
		}
	}

	public class App : Application
	{
		public override void Initialize()
		{
			this.Styles.Add(new FluentTheme());
			this.RequestedThemeVariant = ThemeVariant.Dark;
		}

		/// <summary>
		/// The body text of iOS has 17 points in the usual size
		/// </summary>
		private static double GetTextScale() => (UIFont.PreferredBody?.PointSize ?? 17) / 17;

		public override void OnFrameworkInitializationCompleted()
		{
			// The maps and scenarios from the project folder
			OpenCiv1.Editor.EditorFiles.BuiltInFolder = NSBundle.MainBundle.ResourcePath;

#if DEBUG
			SoundOutput.Test();
#endif

			TurnNotifications.Register();
			Sharing.ShowFile = ShareSheet.Show;
			TextSize.GetDeviceScale = GetTextScale;
			MessageView.Announce = text =>
			{
				if (UIAccessibility.IsVoiceOverRunning)
				{
					UIAccessibility.PostNotification(UIAccessibilityPostNotification.Announcement, new NSString(text));
				}
			};
			AutoBackup.Folder = new BackupFolder();
			AutoBackup.DeviceName = UIDevice.CurrentDevice.Model;
			expanded::OpenCiv1.UI.ExpandedApp.Prepare(GetTextScale);

			GameHost view = new();

			if (this.ApplicationLifetime is ISingleViewApplicationLifetime singleView)
			{
				singleView.MainView = view;
			}

			if (this.TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
			{
				activatable.Deactivated += (_, e) => { if (e.Kind == ActivationKind.Background) view.OnBackground(); };
				activatable.Activated += (_, e) =>
				{
					if (e is FileActivatedEventArgs files)
					{
						view.Receive(files.Files);
					}
					else if (e.Kind == ActivationKind.Background)
					{
						view.OnForeground();
					}
				};
			}

			base.OnFrameworkInitializationCompleted();
		}
	}
}
