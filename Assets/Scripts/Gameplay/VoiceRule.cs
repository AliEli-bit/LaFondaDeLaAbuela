namespace Fonda
{
    /// <summary>What the grandma is saying, from most to least important when two lines want to play at once.</summary>
    public enum VoiceLine { Opening, Order, Hint, Combo, Tip, Coin, Sauce }

    /// <summary>
    /// Rules of the grandma's voice (S7) with no engine in them: which line wins when two want to play, which variant
    /// comes next, when the "lo de siempre" hint is due and who counts as a bad tipper.
    /// </summary>
    public static class VoiceRule
    {
        /// <summary>Higher wins. The tip thanks is the first to give way; the opening and her grumbles cut anything.</summary>
        public static int PriorityOf(VoiceLine line)
        {
            switch (line)
            {
                case VoiceLine.Tip: return 1;
                case VoiceLine.Order:
                case VoiceLine.Hint: return 2;
                case VoiceLine.Combo: return 3;
                case VoiceLine.Coin:
                case VoiceLine.Sauce: return 4;
                default: return 5; // Opening
            }
        }

        /// <summary>A line plays when she is quiet, or when it matters more than what she is saying; it never interrupts an equal one.</summary>
        public static bool CanPlay(bool speaking, int currentPriority, int priority) => !speaking || priority > currentPriority;

        /// <summary>
        /// A variant of <paramref name="count"/> chosen with <paramref name="random01"/> in [0, 1), never the one just
        /// said (<paramref name="last"/>, -1 for none) when there is another. -1 when there are none.
        /// </summary>
        public static int PickVariant(int count, int last, float random01)
        {
            if (count <= 0) return -1;
            if (count == 1) return 0;
            bool skip = last >= 0 && last < count;
            int pool = skip ? count - 1 : count;
            int pick = (int)(random01 * pool);
            if (pick < 0) pick = 0;
            if (pick > pool - 1) pick = pool - 1;
            return skip && pick >= last ? pick + 1 : pick;
        }

        /// <summary>The grandma remembers what the regular wants once he has waited long enough, and only once.</summary>
        public static bool HintDue(float waitedSeconds, float afterSeconds, bool alreadyHinted) =>
            !alreadyHinted && waitedSeconds >= afterSeconds;
    }
}
