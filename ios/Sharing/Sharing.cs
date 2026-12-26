using OpenCiv1.Editor;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Sends a file to another player
	/// </summary>
	public static class Sharing
	{
		private static string Folder => Path.Combine(Path.GetTempPath(), "Shared");

		/// <summary>Shows the choices of the system for a file, set by the platform host</summary>
		public static Action<string>? ShowFile = null;

		public static void Send(SharedFile file) => Send(file.FileName, file.Write());

		public static void Send(string fileName, byte[] data)
		{
			// The files which were sent earlier aren't needed any more
			if (Directory.Exists(Folder))
			{
				Directory.Delete(Folder, true);
			}

			Directory.CreateDirectory(Folder);

			string path = Path.Combine(Folder, fileName);
			File.WriteAllBytes(path, data);
			ShowFile?.Invoke(path);
		}
	}
}
