using BackgroundTasks;
using Foundation;
using OpenCiv1.Enhancements;
using OpenCiv1.Multiplayer;
using UserNotifications;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Tells the player about their turn and new messages in online games while the app isn't open.
	/// iOS decides when the app may ask the server in the background, usually a few times a day for an app that is often used
	/// </summary>
	public static class TurnNotifications
	{
		private const string TaskIdentifier = "local.openciv1.ipad.turns";

		private static bool registered = false;

		/// <summary>The other game in this app. iOS only wakes the app once for both</summary>
		public static Func<bool>? OtherWaits = null;
		public static Func<Task>? CheckOther = null;
		public static Action? ScheduleOther = null;

		/// <summary>True if there is an online game which can change</summary>
		public static bool Waits() => MultiplayerEntry.List().Any(entry => entry.IsOnline && !entry.Gone && entry.State is not { Finished: true });

		/// <summary>
		/// Has to be called while the app starts
		/// </summary>
		public static void Register()
		{
			registered = BGTaskScheduler.Shared.Register(TaskIdentifier, null, task => _ = CheckAsync(task));
		}

		public static async void Ask()
		{
			try
			{
				await UNUserNotificationCenter.Current.RequestAuthorizationAsync(UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound);
			}
			catch (Exception e)
			{
				Console.WriteLine($"Notifications: {e.Message}");
			}
		}

		/// <summary>
		/// Asks iOS for time in the background if there is a game to wait for
		/// </summary>
		public static void Schedule()
		{
			UpdateReminders();

			// The game that is registered asks for both
			ScheduleOther?.Invoke();

			if (!registered || (!Waits() && OtherWaits?.Invoke() != true))
				return;

			BGAppRefreshTaskRequest request = new(TaskIdentifier) { EarliestBeginDate = NSDate.FromTimeIntervalSinceNow(15 * 60) };

#pragma warning disable CA1422 // The replacement only exists since iOS 27
			if (!BGTaskScheduler.Shared.Submit(request, out NSError? error))
			{
				Console.WriteLine($"Background check: {error?.LocalizedDescription}");
			}
#pragma warning restore CA1422
		}

		/// <summary>
		/// The device itself reminds of the turns that are known now, so it works without a connection
		/// </summary>
		private static void UpdateReminders()
		{
			try
			{
				foreach (MultiplayerEntry entry in MultiplayerEntry.List().Where(entry => entry.IsOnline))
				{
					string identifier = $"{entry.Code}-reminder";

					if (EnhancementSettings.IsOn(Enhancement.Reminders) && TurnReminder.Create(entry, DateTimeOffset.UtcNow.ToUnixTimeSeconds()) is TurnReminder reminder)
					{
						UNMutableNotificationContent content = new() { Title = entry.Name, Body = reminder.Text, Sound = UNNotificationSound.Default };

						// The same identifier replaces the old one
						UNUserNotificationCenter.Current.AddNotificationRequest(UNNotificationRequest.FromIdentifier(identifier, content,
							UNTimeIntervalNotificationTrigger.CreateTrigger(reminder.Seconds, false)), null);
					}
					else
					{
						UNUserNotificationCenter.Current.RemovePendingNotificationRequests(new[] { identifier });
					}
				}
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"Reminders: {e.Message}");
			}
		}

		private static async Task CheckAsync(BGTask task)
		{
			int completed = 0;

			void Complete(bool success)
			{
				if (Interlocked.Exchange(ref completed, 1) == 0)
				{
					task.SetTaskCompleted(success);
				}
			}

			task.ExpirationHandler = () => Complete(false);

			try
			{
				Schedule();
				await NotifyAsync();

				if (CheckOther != null)
				{
					await CheckOther();
				}

				Complete(true);
			}
			catch (Exception e)
			{
				Console.WriteLine($"Background check: {e}");
				Complete(false);
			}
		}

		/// <summary>
		/// Asks the server for the turns and messages, and shows the new ones
		/// </summary>
		public static async Task NotifyAsync()
		{
			foreach ((MultiplayerEntry entry, string text) in await MultiplayerEntry.FindNewsAsync())
			{
				UNMutableNotificationContent content = new()
				{
					Title = entry.Name,
					Body = text,
					Sound = UNNotificationSound.Default
				};

				// A newer one for the same game replaces the old one
				await UNUserNotificationCenter.Current.AddNotificationRequestAsync(UNNotificationRequest.FromIdentifier(entry.Code, content, null));
			}

			// Also for the turns that have just arrived
			UpdateReminders();
		}
	}
}
