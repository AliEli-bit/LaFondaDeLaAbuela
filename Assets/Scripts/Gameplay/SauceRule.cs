using UnityEngine;

namespace Fonda
{
    /// <summary>How a type of customer takes a squirt of sauce (GDD "Salsas"): it likes it, does not care, or is annoyed.</summary>
    public enum SauceReaction { Likes, Indifferent, Annoyed, VeryAnnoyed }

    /// <summary>
    /// What the first squirt a customer receives does (GDD "Salsas"): likes +20 % patience and ×1.25 tip; does not care
    /// nothing; annoyed -20 % patience, ×0.75 tip and the combo resets; the stingy one doubly so (-40 %, ×0.5).
    /// </summary>
    public static class SauceRule
    {
        public const float LikesPatience = 0.20f;
        public const float AnnoyedPatience = 0.20f;
        public const float VeryAnnoyedPatience = 0.40f;
        public const float LikesTip = 1.25f;
        public const float AnnoyedTip = 0.75f;
        public const float VeryAnnoyedTip = 0.50f;

        /// <summary>Patience gained (positive) or lost (negative) by a customer with this much patience at most.</summary>
        public static float PatienceChange(SauceReaction reaction, float maxPatience)
        {
            switch (reaction)
            {
                case SauceReaction.Likes: return LikesPatience * maxPatience;
                case SauceReaction.Annoyed: return -AnnoyedPatience * maxPatience;
                case SauceReaction.VeryAnnoyed: return -VeryAnnoyedPatience * maxPatience;
                default: return 0f;
            }
        }

        public static float TipMultiplier(SauceReaction reaction)
        {
            switch (reaction)
            {
                case SauceReaction.Likes: return LikesTip;
                case SauceReaction.Annoyed: return AnnoyedTip;
                case SauceReaction.VeryAnnoyed: return VeryAnnoyedTip;
                default: return 1f;
            }
        }

        /// <summary>An annoyed customer breaks the speed combo.</summary>
        public static bool BreaksCombo(SauceReaction reaction) =>
            reaction == SauceReaction.Annoyed || reaction == SauceReaction.VeryAnnoyed;

        /// <summary>
        /// The coins after the multiplier. A bigger tip rounds half up and a smaller one rounds half down, so even a
        /// one-coin tip is cut by an annoyed customer and raised by a pleased one.
        /// </summary>
        public static int ScaleCoins(int coins, float multiplier)
        {
            if (coins <= 0) return 0;
            float scaled = coins * multiplier;
            return multiplier >= 1f ? Mathf.FloorToInt(scaled + 0.5f) : Mathf.Max(0, Mathf.CeilToInt(scaled - 0.5f));
        }
    }
}
