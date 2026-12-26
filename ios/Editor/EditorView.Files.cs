using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenCiv1.Editor;

namespace OpenCiv1.UI
{
	public partial class EditorView
	{
		private const string DefaultMapName = "New map";

		#region List of files
		/// <summary>
		/// Shows the list of files, or the document which was open before a game was started from the editor
		/// </summary>
		public void Open()
		{
			if (this.document == null)
			{
				ShowFiles();
			}
			else
			{
				ShowDocument();
			}
		}

		private void ShowFiles()
		{
			this.document = null;
			this.editor.IsVisible = false;
			this.home.IsVisible = true;
			HideMessage();

			StackPanel list = new() { MaxWidth = 860, Margin = new Thickness(16, 12, 16, 40), Spacing = 4 };

			DockPanel header = new();
			Button back = EditorUi.Button("‹ Start", this.close);
			DockPanel.SetDock(back, Dock.Left);
			header.Children.Add(back);
			header.Children.Add(new TextBlock { Text = "Map & Save Editor", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(12, 6), VerticalAlignment = VerticalAlignment.Center });
			list.Children.Add(header);

			if (EditorFiles.FindDraft() is EditorFile draft)
			{
				list.Children.Add(EditorUi.Heading("Not saved yet"));
				list.Children.Add(EditorUi.ListItem(draft.Title, draft.Details, () => OpenDocument(() => EditorDocument.Open(draft)),
					EditorUi.Button("Discard", () => Confirm("Discard the unsaved changes?", draft.Details, "Discard", () => { EditorFiles.DeleteDraft(); ShowFiles(); }))));
			}

			list.Children.Add(EditorUi.Heading("New map"));
			list.Children.Add(EditorUi.Row(
				EditorUi.Button("Random", () => OpenDocument(() => CreateMap(document => document.GenerateRandomMap(1, 1, 1, 1, Random.Shared.Next(0x8000))), true)),
				EditorUi.Button("Earth", () => OpenDocument(() => CreateMap(document => document.LoadEarthMap()), true)),
				EditorUi.Button("Empty ocean", () => OpenDocument(() => CreateMap(document => document.AddPolarCaps()), true))));

			AddFiles(list, "Maps", EditorFiles.ListMaps(), "There are no maps yet.");
			AddFiles(list, "Scenarios", EditorFiles.ListScenarios(), "Open a saved game and save it as a scenario.");
			AddFiles(list, "Saved games", EditorFiles.ListSaves(), "There are no saved games yet.");

			List<EditorFile> backups = EditorFiles.ListBackups();

			if (backups.Count > 0)
			{
				list.Children.Add(EditorUi.Heading("Backups"));
				list.Children.Add(EditorUi.Text("The editor keeps the last 30 saved games it has replaced or deleted."));
				list.Children.Add(EditorUi.Button($"Show {backups.Count} backups", ShowBackups));
			}

			this.home.Children.Clear();
			this.home.Children.Add(new ScrollViewer { Content = list });
		}

		private static EditorDocument CreateMap(Action<EditorDocument> change)
		{
			EditorDocument document = EditorDocument.NewMap(DefaultMapName);
			document.Edit("New map", () => change(document));

			return document;
		}

		private void AddFiles(StackPanel list, string title, List<EditorFile> files, string emptyText)
		{
			list.Children.Add(EditorUi.Heading(title));

			if (files.Count == 0)
			{
				list.Children.Add(EditorUi.Text(emptyText));
			}

			foreach (EditorFile file in files)
			{
				string details = file.ReadOnly ? string.Join(", ", new string[] { "Included in the app", file.Details }.Where(text => text.Length > 0)) :
					file.Details.Length > 0 ? file.Details : file.Modified.ToString("g");
				Button more = EditorUi.Button("•••", () => ShowFileDialog(file));
				Avalonia.Automation.AutomationProperties.SetName(more, $"More for {file.Title}");

				list.Children.Add(EditorUi.ListItem(file.Title, details, () => OpenDocument(() => EditorDocument.Open(file)), more));
			}
		}

		private void ShowBackups()
		{
			StackPanel list = new() { Spacing = 4 };

			foreach (EditorFile file in EditorFiles.ListBackups())
			{
				list.Children.Add(EditorUi.ListItem(file.Title, file.Details, () => { HideDialog(); OpenDocument(() => EditorDocument.Open(file)); }));
			}

			ShowDialog("Backups", "Open a backup and save it to a slot to restore it.", list, ("Close", EditorUi.AccentBrush, HideDialog));
		}

		private void ShowFileDialog(EditorFile file)
		{
			List<(string, IBrush?, Action)> buttons = new() { ("Cancel", null, HideDialog) };

			void Try(Action action)
			{
				HideDialog();

				try
				{
					action();
				}
				catch (Exception e)
				{
					ShowError(e);
				}

				ShowFiles();
			}

			if (file.Kind != EditorFileKind.Save)
			{
				string kind = (file.Kind == EditorFileKind.Map) ? "map" : "scenario";

				buttons.Add(("Duplicate", null, () => AskText($"Name of the new {kind}", file.Title + " copy", 40, "Duplicate", name => Try(() => EditorFiles.Copy(file, name, false)))));

				if (!file.ReadOnly)
				{
					buttons.Add(("Rename", null, () => AskText($"New name of the {kind}", file.Title, 40, "Rename", name => Try(() => EditorFiles.Copy(file, name, true)))));
				}
			}

			buttons.Add(("Share", null, () => Try(() => Sharing.Send(SharedFile.Create(file)))));

			if (!file.ReadOnly)
			{
				buttons.Add(("Delete", EditorUi.DangerBrush, () => Confirm($"Delete {file.Title}?",
					(file.Kind == EditorFileKind.Map) ? "The map can't be restored." : "A copy is kept in the backups.", "Delete", () => Try(() => EditorFiles.Delete(file)))));
			}

			buttons.Add(("Open", EditorUi.AccentBrush, () => { HideDialog(); OpenDocument(() => EditorDocument.Open(file)); }));
			ShowDialog(file.Title, string.Join("\n", new string[] { file.Details, file.Modified.ToString("f") }.Where(text => text.Length > 0)), null, buttons.ToArray());
		}

		private void ShowError(Exception e)
		{
			if (e is not EditorException)
			{
				Console.WriteLine(e);
			}

			ShowDialog("This didn't work", e.Message, null, ("OK", EditorUi.AccentBrush, HideDialog));
		}

		/// <summary>
		/// Opens a document in the background, loading the graphics takes some time
		/// </summary>
		private async void OpenDocument(Func<EditorDocument> open, bool paint = false)
		{
			if (this.dialog.IsVisible)
				return;

			ShowDialog("Loading…", null, null);

			try
			{
				EditorDocument newDocument = await Task.Run(() =>
				{
					EditorDocument result = open();
					result.Draw();
					return result;
				});

				HideDialog();
				this.document = newDocument;
				this.tab = Tab.Map;
				// A new map can be painted at once, an existing one is not changed by an accidental touch
				this.tool = paint ? Tool.Brush : Tool.Move;
				this.paintTerrain = TerrainTypeEnum.Grassland;
				this.paintImprovement = TerrainImprovementFlagsEnum.None;
				this.selectedCell = null;
				this.selectedCityID = -1;
				this.moveSource = null;
				this.playerID = Math.Max(1, newDocument.HumanPlayerID);
				this.fogPlayerID = this.playerID;
				this.panelScroll.Offset = default;
				this.home.IsVisible = false;
				this.editor.IsVisible = true;
				this.canvas.UpdatePicture(newDocument.Picture, null);
				ShowDocument();

				// The size is known after the layout
				Dispatcher.UIThread.Post(() =>
				{
					this.canvas.ShowAll();

					if (!newDocument.IsMap && newDocument.GetCities(this.playerID).FirstOrDefault()?.Position is OpenCiv1.Graphics.GPoint city)
					{
						this.canvas.CenterOn(city, false);
					}
				}, DispatcherPriority.Background);
			}
			catch (Exception e)
			{
				ShowError(e);
			}
		}

		private void CloseDocument()
		{
			if (!this.Document.Modified)
			{
				this.Document.DiscardDraft();
				ShowFiles();
				return;
			}

			ShowDialog("Save the changes?", null, null,
				("Cancel", null, HideDialog),
				("Don't save", EditorUi.DangerBrush, () => { HideDialog(); this.Document.DiscardDraft(); ShowFiles(); }),
				("Save…", EditorUi.AccentBrush, ShowSaveDialog));
		}

		/// <summary>
		/// The app can be closed at any time while it's in the background
		/// </summary>
		public void OnBackground()
		{
			try
			{
				this.document?.SaveDraft();
			}
			catch (IOException e)
			{
				Console.WriteLine(e);
			}
		}
		#endregion

		#region Save
		private void ShowSaveDialog()
		{
			EditorDocument document = this.Document;
			EditorFile? file = document.File;
			StackPanel choices = new() { Spacing = 4 };

			if (file != null)
			{
				choices.Children.Add(EditorUi.ListItem($"Replace {file.Title}", (file.Kind == EditorFileKind.Map) ? "" : "The old one is kept in the backups.", () => Save(file)));
			}

			if (document.IsMap)
			{
				choices.Children.Add(EditorUi.ListItem("Save as a new map…", "", () => AskText("Name of the map", document.Name, 40, "Save", name =>
				{
					document.Name = name;
					SaveNew(new EditorFile { Kind = EditorFileKind.Map, Path = EditorFiles.GetMapPath(name), Title = name });
				})));
			}
			else
			{
				List<EditorFile> saves = EditorFiles.ListSaves();

				for (int slot = 0; slot < 4; slot++)
				{
					EditorFile? existing = saves.FirstOrDefault(save => save.Slot == slot);

					if (file?.Kind == EditorFileKind.Save && file.Slot == slot)
						continue;

					EditorFile target = new() { Kind = EditorFileKind.Save, Slot = slot, Path = EditorFiles.GetSlotPath(slot), Title = EditorFiles.GetSlotName(slot) };
					choices.Children.Add(EditorUi.ListItem(target.Title, existing == null ? "Empty" : $"Replaces: {existing.Details}", () => Save(target)));
				}

				choices.Children.Add(EditorUi.ListItem("Save as a scenario…", "Scenarios can be included in the app", () => AskText("Name of the scenario", document.Name, 40, "Save", name =>
				{
					document.Name = name;
					SaveNew(new EditorFile { Kind = EditorFileKind.Scenario, Path = EditorFiles.GetScenarioPath(name), Title = name });
				})));

				choices.Children.Add(EditorUi.ListItem("Save the terrain as a map…", "Without cities and units", () => AskText("Name of the map", document.Name, 40, "Save", SaveTerrain)));
			}

			ShowDialog("Save", null, choices, ("Cancel", null, HideDialog));
		}

		private void SaveTerrain(string name)
		{
			void Write()
			{
				try
				{
					CustomMap map = this.Document.CreateMap();
					map.Name = name;
					map.Save(EditorFiles.GetMapPath(name));
					ShowMessage($"Saved the map {name}.");
				}
				catch (Exception e)
				{
					ShowError(e);
				}
			}

			ConfirmReplace(EditorFiles.GetMapPath(name), name, Write);
		}

		private void ConfirmReplace(string path, string name, Action action)
		{
			if (File.Exists(path))
			{
				Confirm($"Replace {name}?", "There already is one with this name.", "Replace", action);
			}
			else
			{
				action();
			}
		}

		private void SaveNew(EditorFile file) => ConfirmReplace(file.Path, file.Title, () => Save(file));

		private void Save(EditorFile file, Action? next = null)
		{
			HideDialog();

			void Write()
			{
				try
				{
					this.Document.Save(file);
					ShowDocument();
					ShowMessage($"Saved to {file.Title}.");
					next?.Invoke();
				}
				catch (Exception e)
				{
					ShowError(e);
				}
			}

			CheckBefore("Save anyway", Write);
		}

		/// <summary>
		/// Warns about the serious problems before the action
		/// </summary>
		private void CheckBefore(string buttonText, Action action)
		{
			EditorDocument.Problem[] problems = this.Document.Check().Where(problem => problem.Serious).ToArray();

			if (problems.Length == 0)
			{
				action();
				return;
			}

			ShowDialog("There are problems", string.Join("\n", problems.Take(8).Select(problem => "• " + problem.Text)), null,
				("Cancel", null, HideDialog),
				(buttonText, EditorUi.DangerBrush, () => { HideDialog(); action(); }),
				("Show problems", EditorUi.AccentBrush, ShowCheckDialog));
		}

		private void ShowCheckDialog()
		{
			List<EditorDocument.Problem> problems = this.Document.Check();
			StackPanel list = new() { Spacing = 4 };

			foreach (EditorDocument.Problem problem in problems.Take(50))
			{
				list.Children.Add(EditorUi.ListItem((problem.Serious ? "⚠ " : "") + (problem.Position is OpenCiv1.Graphics.GPoint position ? $"At {position.X}, {position.Y}" : "Game"), "", () =>
				{
					if (problem.Position is OpenCiv1.Graphics.GPoint cell)
					{
						HideDialog();
						SelectCell(cell);
						this.canvas.CenterOn(cell);
					}
				}));
				list.Children.Add(EditorUi.Text(problem.Text));
			}

			List<(string, IBrush?, Action)> buttons = new() { ("Close", EditorUi.AccentBrush, HideDialog) };

			if (problems.Any(problem => problem.Serious))
			{
				buttons.Insert(0, ("Repair", null, () => { HideDialog(); Apply("Repair", this.Document.Repair); ShowCheckDialog(); }));
			}

			ShowDialog("Check", (problems.Count == 0) ? "No problems found." : null, list, buttons.ToArray());
		}
		#endregion

		#region Play
		private void Play()
		{
			if (this.Document.IsMap)
			{
				if (this.Document.Check().FirstOrDefault(problem => problem.Serious) is EditorDocument.Problem problem)
				{
					ShowDialog("This map can't be played yet", problem.Text, null, ("OK", EditorUi.AccentBrush, HideDialog));
				}
				else
				{
					// The changes stay in the editor, but the app could be closed during the game
					OnBackground();
					this.playMap(this.Document.CreateMap());
				}

				return;
			}

			EditorFile? file = this.Document.File;

			if (file?.Kind == EditorFileKind.Save && !this.Document.Modified)
			{
				StartSave(file.Slot);
				return;
			}

			StackPanel choices = new() { Spacing = 4 };
			List<EditorFile> saves = EditorFiles.ListSaves();

			foreach (int slot in Enumerable.Range(0, 4).Concat((file?.Kind == EditorFileKind.Save && file.Slot > 3) ? new int[] { file.Slot } : Array.Empty<int>()))
			{
				string details = saves.FirstOrDefault(save => save.Slot == slot)?.Details ?? "Empty";
				EditorFile target = new() { Kind = EditorFileKind.Save, Slot = slot, Path = EditorFiles.GetSlotPath(slot), Title = EditorFiles.GetSlotName(slot) };

				choices.Children.Add(EditorUi.ListItem((file?.Kind == EditorFileKind.Save && file.Slot == slot) ? target.Title + " (opened from here)" : target.Title,
					details, () => Save(target, () => StartSave(slot))));
			}

			ShowDialog("Save and play", "Choose where to save the game. An existing one is kept in the backups.", choices, ("Cancel", null, HideDialog));
		}

		private void StartSave(int slot)
		{
			// The game can replace the file, so it has to be opened again after that
			ShowFiles();
			this.playSave(slot);
		}
		#endregion
	}
}
