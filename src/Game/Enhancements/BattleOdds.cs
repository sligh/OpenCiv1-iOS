namespace OpenCiv1.Enhancements
{
	public static class BattleOdds
	{
		/// <summary>
		/// The chance of the attacker. Both throw a number from 0 to their strength, and the defender also wins a tie
		/// </summary>
		public static double GetChance(int attackStrength, int defenseStrength)
		{
			long attackCount = Math.Max(0, attackStrength) + 1L;
			long defenseCount = Math.Max(0, defenseStrength) + 1L;
			// For each number of the attacker: how many lower ones the defender can have
			long better = (attackCount <= defenseCount) ? attackCount * (attackCount - 1) / 2 :
				(defenseCount * (defenseCount - 1) / 2) + ((attackCount - defenseCount) * defenseCount);

			return better / (double)(attackCount * defenseCount);
		}

		/// <summary>
		/// A chance is only shown as certain if it is
		/// </summary>
		public static string Format(double chance) => (chance <= 0) ? "0%" : (chance >= 1) ? "100%" : $"{Math.Clamp((int)Math.Round(chance * 100), 1, 99)}%";
	}
}
