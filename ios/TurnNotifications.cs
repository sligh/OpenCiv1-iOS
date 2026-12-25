using BackgroundTasks;
using Foundation;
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
			if (!registered || !MultiplayerEntry.List().Any(entry => entry.IsOnline && !entry.Gone && entry.State is not { Finished: true }))
				return;

			BGAppRefreshTaskRequest request = new(TaskIdentifier) { EarliestBeginDate = NSDate.FromTimeIntervalSinceNow(15 * 60) };

#pragma warning disable CA1422 // The replacement only exists since iOS 27
			if (!BGTaskScheduler.Shared.Submit(request, out NSError? error))
			{
				Console.WriteLine($"Background check: {error?.LocalizedDescription}");
			}
#pragma warning restore CA1422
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

				Complete(true);
			}
			catch (Exception e)
			{
				Console.WriteLine($"Background check: {e}");
				Complete(false);
			}
		}
	}
}
