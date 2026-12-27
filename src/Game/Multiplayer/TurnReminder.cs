namespace OpenCiv1.Multiplayer
{
	/// <summary>
	/// When a player should be reminded of a turn, and what of
	/// </summary>
	public record TurnReminder(int Seconds, string Text)
	{
		private const int Day = 86400;

		/// <param name="now">Seconds since 1970 on this device</param>
		/// <returns>Null if nobody waits for this player, or the time for the reminder is over</returns>
		public static TurnReminder? Create(MultiplayerEntry entry, long now)
		{
			if (entry.State is not { YourTurn: true } state || entry.IsWatching || entry.Gone || entry.HasOutbox)
				return null;

			// The clock of the server can be different
			long waited = Math.Max(0, state.Time + Math.Max(0, now - state.Received) - state.TurnStarted);
			// A quarter of the time is left then
			long time = (state.Limit > 0) ? Math.Min(Day, state.Limit * 3600L * 3 / 4) : Day;

			if (waited >= time)
				return null;

			string others = string.Join(" and ", state.Others.Select(player => player.Name));
			string verb = (state.Others.Count() == 1) ? "waits" : "wait";
			long left = (state.Limit * 3600L - time) / 3600;

			return new((int)(time - waited), $"{others} {verb} for your turn." + ((state.Limit > 0) ? $" In {left} hour{((left == 1) ? "" : "s")} the computer can play it." : ""));
		}
	}
}
