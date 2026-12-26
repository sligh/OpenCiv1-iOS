using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenCiv1.Editor;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The part of the enhancements page with the backups
	/// </summary>
	public class BackupControls : StackPanel
	{
		private readonly bool canRestore;
		private GameBackup? opened = null;
		private string message = "";
		private bool working = false;

		/// <param name="canRestore">Not while a game runs, it would save over the restored games</param>
		public BackupControls(bool canRestore)
		{
			this.canRestore = canRestore;
			this.Spacing = 6;
			Show();
		}

		private void Show()
		{
			this.Children.Clear();

			if (this.opened is GameBackup backup)
			{
				this.Children.Add(EditorUi.Text($"Backup from {backup.Time:f}: {backup.GameCount} saved games, {backup.MapCount} maps and scenarios, {backup.OnlineGameCount} online games.\n" +
					"Saved games in the same slots are replaced. The games you have now are kept as a file in the folder 'Backups' of the app."));
				this.Children.Add(EditorUi.Row(
					EditorUi.Button("Restore now", Restore, EditorUi.DangerBrush),
					EditorUi.Button("Cancel restore", () => { this.opened = null; Show(); })));
				return;
			}

			string folder = AutoBackup.FolderName;

			this.Children.Add(EditorUi.Text((folder.Length == 0) ?
				$"Off. Choose a folder, for example in iCloud Drive, then the app saves your games, maps, plans and online games there whenever you leave it. The last {AutoBackup.BackupCount} backups are kept." :
				$"On, in the folder '{folder}'. " + ((AutoBackup.LastTime == default) ? "There is no backup yet." : $"The last one is from {AutoBackup.LastTime:g}.")));

			if (AutoBackup.LastError.Length > 0)
			{
				this.Children.Add(EditorUi.Text($"The last backup didn't work: {AutoBackup.LastError} Choose the folder again."));
			}

			if (this.message.Length > 0)
			{
				this.Children.Add(EditorUi.Text(this.message));
			}

			List<Control> buttons = new();

			if (AutoBackup.Folder != null)
			{
				buttons.Add(EditorUi.Button((folder.Length == 0) ? "Choose backup folder" : "Other folder", ChooseFolder, (folder.Length == 0) ? EditorUi.AccentBrush : null));
			}

			if (folder.Length > 0)
			{
				buttons.Add(EditorUi.Button("Back up now", () => Run(() => AutoBackup.Run(true) ? "The backup is ready." : "")));
				buttons.Add(EditorUi.Button("Stop backups", () => { AutoBackup.Stop(); this.message = "The files in the folder stay there."; Show(); }));
			}

			buttons.Add(EditorUi.Button("Send a backup", Send));

			if (this.canRestore)
			{
				buttons.Add(EditorUi.Button("Restore a backup", ChooseFile));
			}

			this.Children.Add(EditorUi.Row(buttons.ToArray()));
			this.Children.Add(EditorUi.Text("With 'Send a backup' you can move everything to your other device. A backup contains the access to your online games, so don't give it to others."));
		}

		private async void Run(Func<string> action)
		{
			if (this.working)
				return;

			this.working = true;
			this.message = "Please wait…";
			Show();

			try
			{
				this.message = await Task.Run(action);
			}
			catch (Exception e)
			{
				Console.WriteLine(e);
				this.message = e.Message;
			}

			this.working = false;
			Show();
		}

		private async void ChooseFolder()
		{
			try
			{
				if (await AutoBackup.ChooseFolderAsync())
				{
					Run(() => AutoBackup.Run(true) ? "The backup is ready." : "");
				}
			}
			catch (Exception e)
			{
				Console.WriteLine(e);
				this.message = e.Message;
				Show();
			}
		}

		private void Send() => Run(() =>
		{
			GameBackup backup = GameBackup.Create();

			if (backup.IsEmpty)
				return "There is nothing to back up yet.";

			byte[] data = backup.Write();
			Dispatcher.UIThread.Post(() => Sharing.Send($"Civilization backup {backup.Time:yyyy-MM-dd HHmm}.zip", data));

			return "";
		});

		private async void ChooseFile()
		{
			try
			{
				if (TopLevel.GetTopLevel(this) is not TopLevel topLevel)
					return;

				IReadOnlyList<IStorageFile> files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Backup", AllowMultiple = false });

				if (files.Count == 0)
					return;

				using Stream stream = await files[0].OpenReadAsync();
				MemoryStream data = new();
				byte[] buffer = new byte[81920];

				for (int count; data.Length <= GameBackup.MaximumLength && (count = await stream.ReadAsync(buffer)) > 0;)
				{
					data.Write(buffer, 0, count);
				}

				Open(data.ToArray());
			}
			catch (Exception e)
			{
				Console.WriteLine(e);
				this.message = e.Message;
				Show();
			}
		}

		/// <summary>
		/// Shows what's in a backup, nothing is restored yet
		/// </summary>
		public void Open(byte[] data)
		{
			try
			{
				this.opened = GameBackup.Read(data);
				this.message = "";
			}
			catch (EditorException e)
			{
				this.message = e.Message;
			}

			Show();
		}

		private void Restore()
		{
			GameBackup backup = this.opened!;

			this.opened = null;
			Run(() =>
			{
				AutoBackup.Restore(backup);
				return "The backup is restored.";
			});
		}
	}
}
