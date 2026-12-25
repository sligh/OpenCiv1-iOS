using Avalonia.Input;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Translates hardware keyboard keys to the key codes used by the game, matches the desktop MainWindow
	/// </summary>
	public static class KeyMap
	{
		public const int Escape = 0x1b;
		public const int Enter = 0xd;
		public const int Space = 0x20;

		private static readonly Dictionary<Key, int> plainKeys = new()
		{
			{ Key.Escape, Escape }, { Key.Enter, Enter }, { Key.Space, Space },
			{ Key.F1, 0x3b00 }, { Key.F2, 0x3c00 }, { Key.F3, 0x3d00 }, { Key.F4, 0x3e00 }, { Key.F5, 0x3f00 },
			{ Key.F6, 0x4000 }, { Key.F7, 0x4100 }, { Key.F8, 0x4200 }, { Key.F9, 0x4300 }, { Key.F10, 0x4400 },
			{ Key.Down, 0x5000 }, { Key.Left, 0x4b00 }, { Key.Right, 0x4d00 }, { Key.Up, 0x4800 },
			{ Key.Home, 0x4700 }, { Key.End, 0x4f00 }, { Key.PageUp, 0x4900 }, { Key.PageDown, 0x5100 },
			{ Key.NumPad2, 0x5000 }, { Key.NumPad4, 0x4b00 }, { Key.NumPad6, 0x4d00 }, { Key.NumPad8, 0x4800 },
			{ Key.NumPad7, 0x4700 }, { Key.NumPad1, 0x4f00 }, { Key.NumPad9, 0x4900 }, { Key.NumPad3, 0x5100 }
		};

		private static readonly Dictionary<Key, int> shiftKeys = new()
		{
			{ Key.Down, 0x5032 }, { Key.Left, 0x4b34 }, { Key.Right, 0x4d36 }, { Key.Up, 0x4838 },
			{ Key.Home, 0x4737 }, { Key.End, 0x4f31 }, { Key.PageUp, 0x4939 }, { Key.PageDown, 0x5133 }
		};

		private static readonly Dictionary<Key, int> altKeys = new()
		{
			{ Key.A, 0x1e00 }, { Key.D, 0x2000 }, { Key.E, 0x2e00 }, { Key.F, 0x2001 }, { Key.G, 0x2200 }, { Key.H, 0x2300 },
			{ Key.M, 0x3200 }, { Key.O, 0x1800 }, { Key.Q, 0x1000 }, { Key.R, 0x1300 }, { Key.V, 0x2f00 }, { Key.W, 0x1100 }
		};

		public static int? Translate(KeyEventArgs e)
		{
			int code;

			if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
			{
				return altKeys.TryGetValue(e.Key, out code) ? code : null;
			}

			if (e.KeyModifiers.HasFlag(KeyModifiers.Meta) || e.KeyModifiers.HasFlag(KeyModifiers.Control))
			{
				return null;
			}

			bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

			if (shift && shiftKeys.TryGetValue(e.Key, out code))
			{
				return code;
			}

			if (plainKeys.TryGetValue(e.Key, out code))
			{
				return code;
			}

			if (!string.IsNullOrEmpty(e.KeySymbol))
			{
				return e.KeySymbol[0];
			}

			if (e.Key >= Key.A && e.Key <= Key.Z)
			{
				return (shift ? 'A' : 'a') + (e.Key - Key.A);
			}

			if (!shift && e.Key >= Key.D0 && e.Key <= Key.D9)
			{
				return '0' + (e.Key - Key.D0);
			}

			return null;
		}
	}
}
