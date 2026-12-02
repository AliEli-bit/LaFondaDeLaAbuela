using System;
using UnityEngine;

namespace Fonda
{
    /// <summary>How a type of customer takes a squirt of sauce (GDD "Salsas"): it likes it, does not care, or is annoyed.</summary>
    public enum SauceReaction { Likes, Indifferent, Annoyed, VeryAnnoyed }

    /// <summary>
    /// The sauce values of a shift, tunable in <see cref="DifficultySettings"/>. Patience is a share of the customer's
    /// maximum; tips are multipliers. The defaults are the GDD values (see <see cref="SauceRule"/>).
    /// </summary>
    [Serializable]
    public sealed class SauceBalance
    {
        [Tooltip("Share of the maximum patience a customer who likes sauce gains.")]
        [Range(0f, 1f)] public float likesPatience = SauceRule.LikesPatience;
        [Tooltip("Share of the maximum patience an annoyed customer loses.")]
        [Range(0f, 1f)] public float annoyedPatience = SauceRule.AnnoyedPatience;
        [Tooltip("Share of the maximum patience a very annoyed customer (the stingy one) loses.")]
        [Range(0f, 1f)] public float veryAnnoyedPatience = SauceRule.VeryAnnoyedPatience;
        [Min(0f)] public float likesTip = SauceRule.LikesTip;
        [Min(0f)] public float annoyedTip = SauceRule.AnnoyedTip;
        [Min(0f)] public float veryAnnoyedTip = SauceRule.VeryAnnoyedTip;
    }

    /// <summary>
    /// What the first squirt a customer receives does (GDD "Salsas"): likes +20 % patience and ×1.25 tip; does not care
    /// nothing; annoyed -20 % patience, ×0.75 tip and the combo resets; the stingy one doubly so (-40 %, ×0.5).
    /// The constants are the defaults; a <see cref="SauceBalance"/> overrides them.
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
        public static float PatienceChange(SauceReaction reaction, float maxPatience, SauceBalance balance = null)
        {
            switch (reaction)
            {
                case SauceReaction.Likes: return (balance != null ? balance.likesPatience : LikesPatience) * maxPatience;
                case SauceReaction.Annoyed: return -(balance != null ? balance.annoyedPatience : AnnoyedPatience) * maxPatience;
                case SauceReaction.VeryAnnoyed:
                    return -(balance != null ? balance.veryAnnoyedPatience : VeryAnnoyedPatience) * maxPatience;
                default: return 0f;
            }
        }

        public static float TipMultiplier(SauceReaction reaction, SauceBalance balance = null)
        {
            switch (reaction)
            {
                case SauceReaction.Likes: return balance != null ? balance.likesTip : LikesTip;
                case SauceReaction.Annoyed: return balance != null ? balance.annoyedTip : AnnoyedTip;
                case SauceReaction.VeryAnnoyed: return balance != null ? balance.veryAnnoyedTip : VeryAnnoyedTip;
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
