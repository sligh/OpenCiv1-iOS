using Avalonia;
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

	public class App : Application
	{
		public override void Initialize()
		{
			this.Styles.Add(new FluentTheme());
			this.RequestedThemeVariant = ThemeVariant.Dark;
		}

		public override void OnFrameworkInitializationCompleted()
		{
			// The maps and scenarios from the project folder
			OpenCiv1.Editor.EditorFiles.BuiltInFolder = NSBundle.MainBundle.ResourcePath;

#if DEBUG
			SoundOutput.Test();
#endif

			TurnNotifications.Register();
			Sharing.ShowFile = ShareSheet.Show;
			AutoBackup.Folder = new BackupFolder();
			AutoBackup.DeviceName = UIDevice.CurrentDevice.Model;

			GameView view = new GameView();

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
