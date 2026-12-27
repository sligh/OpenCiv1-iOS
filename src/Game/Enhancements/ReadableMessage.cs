namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// A message or a question of the game as a text, for larger letters and for VoiceOver.
	/// The game thread shows it and waits, the screen answers
	/// </summary>
	public class ReadableMessage
	{
		public const int NoAnswer = -2;
		public const int Closed = -1;

		private volatile int answer = NoAnswer;

		public ReadableMessage(string introduction, string text, int disabledOptions, int checkedOptions, bool help)
		{
			List<string> lines = new();
			List<ReadableOption> options = new();

			text = RemoveSymbols(text);
			introduction = RemoveSymbols(introduction);

			foreach (string line in text.TrimEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				// The same rule as for the original menu
				if (line[0] is ' ' or '_')
				{
					options.Add(new(options.Count, line[1..].Trim(), (disabledOptions & (0x1 << options.Count)) == 0, (checkedOptions & (0x1 << options.Count)) != 0));
				}
				else
				{
					lines.Add(line.Trim());
				}
			}

			// The lines are only as short as they are because of the small screen
			this.Text = Join(introduction.Split('\n').Select(line => line.Trim()).Concat(lines).Where(line => line.Length > 0));
			this.Options = options;
			this.Help = help && options.Count > 0;
		}

		public string Text { get; }
		public IReadOnlyList<ReadableOption> Options { get; }
		/// <summary>The game can explain the options</summary>
		public bool Help { get; }

		/// <summary>The number of the option, or Closed. The game thread reads it</summary>
		public int Answer => this.answer;

		public void Choose(int option)
		{
			if (option == Closed || (option >= 0 && option < this.Options.Count && this.Options[option].Enabled))
			{
				this.answer = option;
			}
		}

		/// <summary>
		/// The original font has pictures in the place of some characters
		/// </summary>
		private static string RemoveSymbols(string text) => new(text.Where(c => c == '\n' || (c >= ' ' && c is not (>= '\x7f' and < '\xa0'))).ToArray());

		/// <summary>A name follows on the next line</summary>
		private static readonly string[] connectingWords = { "the", "a", "an", "of", "from", "with", "to", "by", "in", "and", "our", "your" };

		/// <summary>
		/// Joins the lines of a sentence. Headlines and lists stay on their own lines
		/// </summary>
		private static string Join(IEnumerable<string> lines)
		{
			string result = "";

			foreach (string line in lines)
			{
				bool sameSentence = result.Length > 0 && result[^1] is not ('.' or '!' or '?' or ':') && (char.IsLower(line[0]) || char.IsDigit(line[0]) || connectingWords.Contains(result[(result.LastIndexOfAny(new[] { ' ', '\n' }) + 1)..]));

				result += ((result.Length == 0) ? "" : sameSentence ? " " : "\n") + line;
			}

			return result;
		}
	}

	public record ReadableOption(int Index, string Text, bool Enabled, bool Checked);
}
