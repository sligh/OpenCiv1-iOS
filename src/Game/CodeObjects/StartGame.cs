using OpenCiv1.Enhancements;
using Avalonia.Media;
using System.Diagnostics;

namespace OpenCiv1
{
	public class StartGame
	{
		private OpenCiv1Game parent;

		public StartGame(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Main game entry
		/// </summary>
		public void StartMainGame()
		{
			// this.oCPU.Log.EnterBlock("F0_11a8_0008_Main()");

			// Main menu selection
			this.parent.MainIntro.F2_0000_0000_ShowMainGameIntro();
			
			// Game type, load, etc. menu
			// And then after menu Intro
			ShowLogoAndMainGameMenu();

			// Start Game menu, level, tribe, name
			if (this.parent.Var_6b32_SelectedGameType == 0 || this.parent.Var_6b32_SelectedGameType == 2 || this.parent.Var_6b32_SelectedGameType == 3)
			{
				if (this.parent.Multiplayer != null)
				{
					this.parent.Multiplayer.InitNewGame();
				}
				else
				{
					this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "DIFFS.PIC", true);
					this.parent.StartGameMenu.InitNewGameData();
				}
			}

			this.parent.StartGameMenu.LoadGovernmentImage();

			if (this.parent.Var_6b32_SelectedGameType == 1 && this.parent.Multiplayer == null)
			{
				this.parent.Var_d4cc_MapViewX = this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].XStart - 7;
				this.parent.Var_d75e_MapViewY = 19;

				this.parent.GameEngine.F0_1238_1b44_RedrawMapWithBlankingEffect();
			}

			this.parent.Var_dc48_GameEndType = 0;

			if (this.parent.Multiplayer != null)
			{
				this.parent.Multiplayer.Play();
				this.parent.Var_dc48_GameEndType = 1;
			}

			while (this.parent.Var_dc48_GameEndType == 0)
			{
				this.parent.GameEngine.F0_1238_0092_GameTurn();
			}
		
			this.parent.CommonTools.PlayTune(0, 0);
			this.parent.CommonTools.CloseSoundEngine();
			this.parent.CommonTools.StopGameMainTimer();
		}

		/// <summary>
		/// The size of the world for a new game. Only Civilization Expanded has a choice
		/// </summary>
		private void ApplyWorld()
		{
#if EXPANDED
			WorldInfo world = this.parent.NewGameRules.World;

			// The maps of the editor have the normal size
			if (this.parent.StartupMap != null && world.IsLarge)
			{
				world = WorldInfo.Normal;
			}

			this.parent.GameData.SetWorld(world.Width, world.Height, world.OpenPoles);
#endif
		}

#if EXPANDED
		/// <summary>
		/// The new questions of 'Customize World', on the other side of the screen. The answers are only for this game
		/// </summary>
		private void ChooseWorld()
		{
			GameRules rules = this.parent.NewGameRules;

			// The pictures explain the first four questions, the letters can't be read on them
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 198, 200,
				this.parent.Graphics.GetPixel(this.parent.Var_aa_Screen0_Rectangle.ScreenID, 196, 100));

			rules.LargeWorld = Choose("WORLD SIZE:\n Normal, 80 x 50\n Large, 160 x 100\n", 1, rules.LargeWorld ? 1 : 0) == 1;
			rules.OpenPoles = Choose("POLES:\n Closed\n Open, units cross\n", 51, (rules.OpenPoles ?? rules.LargeWorld) ? 1 : 0) == 1;

			// There is more to explore in a large world
			int length = (rules.Length == GameLength.Short) ? 0 : (rules.LargeWorld || rules.Length == GameLength.Long) ? 2 : 1;

			rules.Length = Choose("GAME LENGTH:\n Short, 325 turns\n Standard, 650 turns\n Long, 975 turns\n", 101, length) switch { 0 => GameLength.Short, 2 => GameLength.Long, _ => GameLength.Standard };
		}

		private int Choose(string text, int y, int defaultIndex)
		{
			int result = -1;

			while (result == -1)
			{
				this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = defaultIndex;
				result = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(text, 8, y, false, false, true);
			}

			return result;
		}
#endif

		/// <summary>
		/// Shows game logo and main game menu
		/// </summary>
		public void ShowLogoAndMainGameMenu()
		{
			//this.oCPU.Log.EnterBlock("F0_11a8_0486_LogoAndMainGameMenu()");

			this.parent.Var_d76a_EarthMap = false;

			if (this.parent.Multiplayer != null)
			{
				this.parent.Var_6b32_SelectedGameType = this.parent.Multiplayer.Open() ? 2 : 1;
				this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;
			}
			else if (this.parent.StartupMap != null)
			{
				this.parent.Var_6b32_SelectedGameType = 2;
				this.parent.MapInitAndIntro.ShowStory = false;
				ApplyWorld();

				this.parent.MapInitAndIntro.GenerateNewMap();

				this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

				this.parent.Graphics.DrawScreenToScreen0WithEffect(0);
				this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);
				this.parent.Graphics.DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);
			}
			else if (this.parent.StartupSaveIndex != -1 && this.parent.LoadAndSave.LoadGame($"CIVIL{this.parent.StartupSaveIndex}.SVE", this.parent.StartupSaveIndex))
			{
				this.parent.Var_6b32_SelectedGameType = 1;
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 7);
			}

			else if (this.parent.StartupGame is (byte[], Graphics.GBitmap) startupGame)
			{
				this.parent.LoadAndSave.LoadGame(startupGame.Save, startupGame.Map);
				this.parent.Var_6b32_SelectedGameType = 1;
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 7);
			}

			if (this.parent.Var_6b32_SelectedGameType != -1)
			{
				// The menu ends the title music, but the game was selected without it
				this.parent.CommonTools.PlayTune(1, 0);
			}

			while (this.parent.Var_6b32_SelectedGameType == -1)
			{
				this.parent.Var_6b32_SelectedGameType = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(
					" Start a New Game\n Load a Saved Game\n EARTH\n Customize World\n View Hall of Fame\n", 100, 140, true, false, true);

				// Let the repeating part of the title music end, which is 288 periods long.
				// The position doesn't have to be exact, because the sound is calculated in blocks.
				int timerValue = this.parent.CommonTools.SoundEngineTimer() - 5269;
				DateTime endTime = DateTime.Now.AddSeconds(5);

				if (timerValue > 0 && this.parent.Sound.Active)
				{
					int part = timerValue / 288;

					while (this.parent.Sound.Active && DateTime.Now < endTime && (this.parent.CommonTools.SoundEngineTimer() - 5269) / 288 == part)
					{
						Thread.Sleep(2);
					}
				}

				this.parent.CommonTools.PlayTune(1, 0);

				switch (this.parent.Var_6b32_SelectedGameType)
				{
					case 0:
						this.parent.Var_7ef6_PlanetLandMass = 1;
						this.parent.Var_7ef8_PlanetTemperature = 1;
						this.parent.Var_7efa_PlanetClimate = 1;
						this.parent.Var_7efc_PlanetAge = 1;
						ApplyWorld();

						// Intro...
						this.parent.MapInitAndIntro.GenerateNewMap();

						this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

						this.parent.Graphics.DrawScreenToScreen0WithEffect(0);
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);
						this.parent.Graphics.DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);
						break;

					case 1:
						if (this.parent.LoadAndSave.ShowLoadGameDialog() == -1)
						{
							this.parent.Var_6b32_SelectedGameType = -1;
						}
						else
						{
							this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 7);
						}
						break;

					case 2:
						this.parent.Var_d76a_EarthMap = true;
						ApplyWorld();

						this.parent.MapInitAndIntro.GenerateNewMap();

						this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

						this.parent.Graphics.DrawScreenToScreen0WithEffect(0);
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);
						this.parent.Graphics.DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);
						break;

					case 3:
						this.parent.CommonTools.TransformPaletteToColor(5, Color.FromRgb(0, 0, 0));
						this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "CUSTOM.PIC", true);
						this.parent.Graphics.DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7ef6_PlanetLandMass = -1;

						while (this.parent.Var_7ef6_PlanetLandMass == -1)
						{
							this.parent.Var_7ef6_PlanetLandMass = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("LAND MASS:\n Small\n Normal\n Large\n", 200, 1, false, true, true);

							if (this.parent.Var_7ef6_PlanetLandMass != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Land");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7ef6_PlanetLandMass;
								this.parent.Var_7ef6_PlanetLandMass = -1;
							}
						}

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7ef8_PlanetTemperature = -1;

						while (this.parent.Var_7ef8_PlanetTemperature == -1)
						{
							this.parent.Var_7ef8_PlanetTemperature = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("TEMPERATURE:\n Cool\n Temperate\n Warm\n", 200, 51, false, true, true);

							if (this.parent.Var_7ef8_PlanetTemperature != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Temperature");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7ef8_PlanetTemperature;
								this.parent.Var_7ef8_PlanetTemperature = -1;
							}
						}

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7efa_PlanetClimate = -1;

						while (this.parent.Var_7efa_PlanetClimate == -1)
						{
							this.parent.Var_7efa_PlanetClimate = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("CLIMATE:\n Arid\n Normal\n Wet\n", 200, 101, false, true, true);

							if (this.parent.Var_7efa_PlanetClimate != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Climate");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7efa_PlanetClimate;
								this.parent.Var_7efa_PlanetClimate = -1;
							}
						}

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7efc_PlanetAge = -1;

						while (this.parent.Var_7efc_PlanetAge == -1)
						{
							this.parent.Var_7efc_PlanetAge = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("AGE:\n 3 billion years\n 4 billion years\n 5 billion years\n", 200, 151, false, true, true);

							if (this.parent.Var_7efc_PlanetAge != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Age");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7efc_PlanetAge;
								this.parent.Var_7efc_PlanetAge = -1;
							}
						}

#if EXPANDED
						ChooseWorld();
#endif
						ApplyWorld();

						// Intro...
						this.parent.MapInitAndIntro.GenerateNewMap();

						this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

						this.parent.Graphics.DrawScreenToScreen0WithEffect(0);
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);
						this.parent.Graphics.DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);
						break;

					case 4:
						this.parent.HallOfFame.F3_0000_002b_ReadHallOfFameFromFile();
						this.parent.HallOfFame.F3_0000_00d7_ShowHallOfFameWindow(-1);

						this.parent.Var_6b32_SelectedGameType = -1;
						break;

					default:
						this.parent.Var_6b32_SelectedGameType = -1;
						break;
				}
			}

			this.parent.StartGameMenu.LoadGameBitmaps();

			this.parent.Var_2f98_PatternAvailable = true;

			if (this.parent.Var_6b32_SelectedGameType == 0 || this.parent.Var_6b32_SelectedGameType == 2 || this.parent.Var_6b32_SelectedGameType == 3)
			{
				this.parent.CommonTools.TransformPaletteToColor(5, Color.FromRgb(0, 0, 0));
			}

			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SP257.PIC", true);
			this.parent.CommonTools.AddDefaultPaletteCycleSlots();
		}
	}
}
