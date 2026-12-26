#if DEBUG
using Avalonia.Threading;
using OpenCiv1.Graphics;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Debug builds only: runs the commands from 'Documents/automation.txt', used to test the app in the simulator.
	/// Commands: launch | tap x y | long x y | key code | text value | wait ms | press button | landscape | background | backup | state
	/// </summary>
	public static class Automation
	{
		public static void Start(GameView view)
		{
			string path = Path.Combine(OpenCiv1Game.MainPath, "automation.txt");

			Task.Run(async () =>
			{
				while (true)
				{
					await Task.Delay(200);

					if (!File.Exists(path))
						continue;

					string[] lines = File.ReadAllLines(path);
					File.Delete(path);

					foreach (string line in lines)
					{
						string[] parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

						if (parts.Length == 0)
							continue;

						if (parts[0] == "wait")
						{
							await Task.Delay(int.Parse(parts[1]));
							continue;
						}

						await Dispatcher.UIThread.InvokeAsync(() => Run(view, parts[0], parts.Length > 1 ? parts[1] : ""));
						await Task.Delay(120);
					}

					File.WriteAllText(path + ".done", await Dispatcher.UIThread.InvokeAsync(view.DescribeState));
				}
			});
		}

		private sealed class TestFolder : OpenCiv1.Enhancements.IBackupFolder
		{
			private readonly string path;
			private readonly BackupFolder folder = new();

			public TestFolder(string path)
			{
				this.path = path;
			}

			public Task<(string Name, string Reference)?> ChooseAsync() =>
				Task.FromResult<(string, string)?>(("Test", BackupFolder.CreateReference(Foundation.NSUrl.FromFilename(this.path))));

			public void Access(string reference, Action<string> action) => this.folder.Access(reference, action);
		}

		private static void Run(GameView view, string command, string argument)
		{
			switch (command)
			{
				case "launch":
					view.SimulateLaunch();
					break;

				case "tap":
				case "long":
					int[] position = argument.Split(' ').Select(int.Parse).ToArray();
					view.SimulateTouch(new GPoint(position[0], position[1]), command == "long");
					break;

				case "key":
					view.SimulateKey(argument.StartsWith("0x") ? Convert.ToInt32(argument, 16) : argument[0]);
					break;

				case "text":
					view.SimulateText(argument);
					break;

				case "press":
					view.SimulateButton(argument);
					break;

				case "background":
					view.OnBackground();
					view.OnForeground();
					break;

				case "backup":
					// The picker of iOS can't be used by the test, the rest is the same
					string folder = Path.Combine(OpenCiv1Game.MainPath, "Backup test");
					Directory.CreateDirectory(folder);
					OpenCiv1.Enhancements.AutoBackup.Folder = new TestFolder(folder);
					_ = OpenCiv1.Enhancements.AutoBackup.ChooseFolderAsync();
					break;

				case "landscape":
					view.SimulateLandscape();
					break;
			}
		}
	}
}
#endif
