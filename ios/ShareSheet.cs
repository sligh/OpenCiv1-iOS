using CoreGraphics;
using Foundation;
using UIKit;

namespace OpenCiv1.UI
{
	/// <summary>
	/// AirDrop, Messages, Mail, Files and the other choices of iOS
	/// </summary>
	public static class ShareSheet
	{
		public static void Show(string path)
		{
			UIWindow[] windows = UIApplication.SharedApplication.ConnectedScenes.ToArray<UIScene>().OfType<UIWindowScene>().SelectMany(scene => scene.Windows).ToArray();
			UIViewController? controller = (windows.FirstOrDefault(window => window.IsKeyWindow) ?? windows.FirstOrDefault(window => window.RootViewController != null))?.RootViewController;

			while (controller?.PresentedViewController != null)
			{
				controller = controller.PresentedViewController;
			}

			if (controller?.View == null)
			{
				Console.WriteLine($"Share: no page for the choices, {windows.Length} windows");
				return;
			}

			UIActivityViewController sheet = new(new NSObject[] { NSUrl.CreateFileUrl(path, null) }, null);

			// The iPad shows it as a popover, which needs a place
			if (sheet.PopoverPresentationController is UIPopoverPresentationController popover)
			{
				CGRect bounds = controller.View.Bounds;

				popover.SourceView = controller.View;
				popover.SourceRect = new CGRect(bounds.GetMidX(), bounds.GetMidY(), 1, 1);
				popover.PermittedArrowDirections = 0;
			}

			controller.PresentViewController(sheet, true, null);
		}
	}
}
