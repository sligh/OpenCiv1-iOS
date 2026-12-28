using Foundation;
using OpenCiv1.Enhancements;
using UIKit;
using UniformTypeIdentifiers;

namespace OpenCiv1.UI
{
	/// <summary>
	/// A folder from the Files app. iOS gives access to it again later with a bookmark
	/// </summary>
	public class BackupFolder : IBackupFolder
	{
		// Both games are in the app, and iOS knows this class by its name, so it needs another one in each
#if EXPANDED
		private class ExpandedPickerDelegate : UIDocumentPickerDelegate
#else
		private class PickerDelegate : UIDocumentPickerDelegate
#endif
		{
			public required TaskCompletionSource<(string, string)?> Result { get; init; }

			public override void DidPickDocument(UIDocumentPickerViewController controller, NSUrl[] urls)
			{
				if (urls.Length == 0)
				{
					this.Result.TrySetResult(null);
					return;
				}

				NSUrl url = urls[0];
				bool access = url.StartAccessingSecurityScopedResource();

				try
				{
					this.Result.TrySetResult((url.LastPathComponent ?? "", CreateReference(url)));
				}
				catch (Exception e)
				{
					this.Result.TrySetException(e);
				}
				finally
				{
					if (access) url.StopAccessingSecurityScopedResource();
				}
			}

			public override void WasCancelled(UIDocumentPickerViewController controller) => this.Result.TrySetResult(null);
		}

		// The picker has only a weak reference to it
		private UIDocumentPickerDelegate? pickerDelegate = null;

		public static string CreateReference(NSUrl url)
		{
			NSData data = url.CreateBookmarkData(0, Array.Empty<string>(), null, out NSError error) ?? throw new IOException(error?.LocalizedDescription ?? "The folder can't be used.");

			return data.GetBase64EncodedString(NSDataBase64EncodingOptions.None);
		}

		public Task<(string Name, string Reference)?> ChooseAsync()
		{
			TaskCompletionSource<(string, string)?> result = new();
			UIViewController controller = ShareSheet.GetController() ?? throw new InvalidOperationException("The folder can't be chosen now.");
			UIDocumentPickerViewController picker = new(new UTType[] { UTTypes.Folder });

#if EXPANDED
			this.pickerDelegate = new ExpandedPickerDelegate { Result = result };
#else
			this.pickerDelegate = new PickerDelegate { Result = result };
#endif
			picker.Delegate = this.pickerDelegate;
			controller.PresentViewController(picker, true, null);

			return result.Task;
		}

		public void Access(string reference, Action<string> action)
		{
			NSUrl url = NSUrl.FromBookmarkData(new NSData(reference, NSDataBase64DecodingOptions.None), 0, null, out _, out NSError error) ??
				throw new IOException(error?.LocalizedDescription ?? "The folder isn't there any more.");
			bool access = url.StartAccessingSecurityScopedResource();

			try
			{
				Exception? exception = null;

				// iCloud Drive could change the folder at the same time
				new NSFileCoordinator().CoordinateWrite(url, 0, out NSError coordinationError, newUrl =>
				{
					try
					{
						action(newUrl.Path!);
					}
					catch (Exception e)
					{
						exception = e;
					}
				});

				if (exception != null)
					throw exception;

				if (coordinationError != null)
					throw new IOException(coordinationError.LocalizedDescription);
			}
			finally
			{
				if (access) url.StopAccessingSecurityScopedResource();
			}
		}

		/// <summary>
		/// Called when the player leaves the app. iOS gives a few seconds more
		/// </summary>
		public static async void RunInBackground()
		{
			if (AutoBackup.FolderName.Length == 0)
				return;

			nint task = UIApplication.BackgroundTaskInvalid;

			void End()
			{
				if (task != UIApplication.BackgroundTaskInvalid)
				{
					UIApplication.SharedApplication.EndBackgroundTask(task);
					task = UIApplication.BackgroundTaskInvalid;
				}
			}

			task = UIApplication.SharedApplication.BeginBackgroundTask(End);

			try
			{
				// The game saves first
				await Task.Delay(1500);
				await Task.Run(() => AutoBackup.Run());
			}
			finally
			{
				End();
			}
		}
	}
}
