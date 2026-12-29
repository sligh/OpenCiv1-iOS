using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv1.Editor;
using OpenCiv1.Research;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Shows a file from another player. Nothing is stored before the player decides it
	/// </summary>
	public class ReceivedView : UserControl
	{
		private readonly Action close;
		private readonly Action<int> playSave;
		private readonly Action<string>? openInOtherGame;

		/// <param name="close">Returns to the page that was shown before</param>
		/// <param name="playSave">Continues the saved game from the slot</param>
		/// <param name="openInOtherGame">Gives the file to Civilization Expanded</param>
		public ReceivedView(Action close, Action<int> playSave, Action<string>? openInOtherGame = null)
		{
			this.openInOtherGame = openInOtherGame;
			this.close = close;
			this.playSave = playSave;
			this.Background = EditorUi.WindowBrush;
		}

		private void ShowPage(string title, params Control[] controls)
		{
			StackPanel list = new() { MaxWidth = 700, Margin = new Thickness(16, 16, 16, 40), Spacing = 6 };

			list.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(2, 6), TextWrapping = TextWrapping.Wrap });
			list.Children.AddRange(controls);
			this.Content = new ScrollViewer { Content = list };
		}

		/// <summary>
		/// Shows the next file, or closes the page after the last one
		/// </summary>
		public void Open()
		{
			string? path = ReceivedFiles.List().FirstOrDefault();

			if (path == null)
			{
				this.close();
				return;
			}

			try
			{
				ShowFile(path, SharedFile.Read(File.ReadAllBytes(path)));
			}
			catch (WrongGameException e) when (this.openInOtherGame != null)
			{
				ShowPage("You received a file", EditorUi.Text(e.Message),
					EditorUi.Button("Open in Civilization Expanded", () => this.openInOtherGame(path), EditorUi.AccentBrush),
					EditorUi.Button("Don't keep it", () => Remove(path)));
			}
			catch (Exception e) when (e is EditorException or IOException or UnauthorizedAccessException)
			{
				ShowError(path, e.Message);
			}
		}

		/// <summary>
		/// The file waits while a game is running
		/// </summary>
		public void ShowWaiting() =>
			ShowPage("You received a file", EditorUi.Text("It's kept, and opens as soon as you leave the current game."), EditorUi.Button("Back to the game", this.close, EditorUi.AccentBrush));

		public void ShowMessage(string message) =>
			ShowPage("This file can't be opened", EditorUi.Text(message), EditorUi.Button("OK", Open, EditorUi.AccentBrush));

		private void ShowError(string path, string message) =>
			ShowPage("This file can't be opened", EditorUi.Text(message), EditorUi.Text("Your own games haven't been changed."), EditorUi.Button("OK", () => Remove(path), EditorUi.AccentBrush));

		private void Remove(string path)
		{
			try
			{
				File.Delete(path);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				Console.WriteLine(e);
				this.close();
				return;
			}

			Open();
		}

		private void ShowFile(string path, SharedFile file)
		{
			List<Control> controls = new();
			string kind = file.Kind switch { SharedFileKind.Save => "saved game", SharedFileKind.Scenario => "scenario", SharedFileKind.Map => "map", _ => "plan" };

			controls.Add(new TextBlock { Text = file.Title, FontSize = 18, Foreground = Brushes.White, Margin = new Thickness(2), TextWrapping = TextWrapping.Wrap });

			if (file.Plan != null)
			{
				controls.Add(EditorUi.Text($"Goals: {string.Join(", ", file.Plan.GetGoals().Select(ResearchTree.Instance.GetName))}"));
			}
			else
			{
				EditorDocument document = file.OpenDocument();

				bool large = document.Game.GameData.IsLargeWorld;

				controls.Insert(0, large ? EditorUi.Text($"A large world with {document.Game.GameData.MapWidth} x {document.Game.GameData.MapHeight} squares.") : ScenarioView.CreatePicture(document));

				if (file.Description.Length > 0)
				{
					controls.Add(EditorUi.Text(file.Description));
				}

				if (file.Kind != SharedFileKind.Map && !large && document.Check().Any(problem => problem.Serious))
				{
					controls.Add(EditorUi.Text("This game has mistakes and could stop. The Map & Save Editor can repair it after you save it."));
				}
			}

			if (file.Kind == SharedFileKind.Save)
			{
				AddSlots(controls, path, file);
			}
			else
			{
				controls.Add(EditorUi.Button("Save", () => Try(path, () =>
				{
					string name = file.Store();
					ShowStored(path, $"The {kind} is saved as \"{name}\". You find it in {file.Kind switch { SharedFileKind.Scenario => "Scenarios & Saves", SharedFileKind.Map => "Map & Save Editor", _ => "Advances" }}.", -1);
				}), EditorUi.AccentBrush));
			}

			controls.Add(EditorUi.Button("Don't keep it", () => Remove(path)));
			ShowPage($"You received a {kind}", controls.ToArray());
		}

		private void AddSlots(List<Control> controls, string path, SharedFile file)
		{
			List<EditorFile> saves = EditorFiles.ListSaves();
			// The other slots belong to the automatic saves. Half of a saved game isn't in the list, but also not free
			int free = Enumerable.Range(0, 4).FirstOrDefault(slot => !File.Exists(EditorFiles.GetSlotPath(slot)) && !File.Exists(EditorFiles.GetSavePath(EditorFiles.GetSlotPath(slot))), -1);

			void Store(int slot) => Try(path, () =>
			{
				file.StoreSave(slot);
				ShowStored(path, $"The game is saved as \"{EditorFiles.GetSlotName(slot)}\".", slot);
			});

			if (free != -1)
			{
				controls.Add(EditorUi.Button($"Save as {EditorFiles.GetSlotName(free)}", () => Store(free), EditorUi.AccentBrush));
			}

			List<Control> used = new();

			foreach (int slot in Enumerable.Range(0, 4).Where(slot => slot != free))
			{
				string name = EditorFiles.GetSlotName(slot);
				string details = saves.FirstOrDefault(save => save.Slot == slot)?.Details ?? "";

				if (details.Length == 0 && free != -1)
					continue;

				used.Add(EditorUi.ListItem($"Replace {name}", details, () =>
					ShowPage($"Replace {name}?", EditorUi.Text($"{details}\n\nA copy is kept in the backups of the Map & Save Editor."),
						EditorUi.Row(EditorUi.Button("Cancel", Open), EditorUi.Button("Replace", () => Store(slot), EditorUi.DangerBrush)))));
			}

			if (used.Count > 0)
			{
				controls.Add(EditorUi.Heading((free != -1) ? "Or replace one of your games" : "All places are in use. Which game should be replaced?"));
				controls.AddRange(used);
			}
		}

		private void ShowStored(string path, string text, int slot)
		{
			// It's stored, so it isn't shown again even if the player closes the app now
			File.Delete(path);

			List<Control> buttons = new() { EditorUi.Button("Done", Open, EditorUi.AccentBrush) };

			if (slot != -1)
			{
				buttons.Add(EditorUi.Button("Play now", () => this.playSave(slot)));
			}

			ShowPage("Saved", EditorUi.Text(text), EditorUi.Row(buttons.ToArray()));
		}

		private void Try(string path, Action action)
		{
			try
			{
				action();
			}
			catch (Exception e) when (e is EditorException or IOException or UnauthorizedAccessException)
			{
				// The received file stays, so it can be tried again
				ShowPage("This didn't work", EditorUi.Text(e.Message), EditorUi.Button("Back", Open, EditorUi.AccentBrush));
			}
		}
	}
}
