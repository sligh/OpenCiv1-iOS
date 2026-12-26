using OpenCiv1.Enhancements;
using UIKit;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Only the iPhone can vibrate, on the iPad iOS ignores it
	/// </summary>
	public static class Vibration
	{
		/// <summary>Has to be called on the UI thread</summary>
		public static void BattleEnded(bool won)
		{
			if (!EnhancementSettings.IsOn(Enhancement.Vibration))
				return;

			using UINotificationFeedbackGenerator generator = new();
			generator.NotificationOccurred(won ? UINotificationFeedbackType.Success : UINotificationFeedbackType.Error);
		}
	}
}
