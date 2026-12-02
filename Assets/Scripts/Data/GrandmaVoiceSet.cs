using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fonda
{
    /// <summary>
    /// The grandma's recorded lines (S7). Filled by the scene builder from Assets/Audio/Grandma; the clips can be
    /// swapped here without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "GrandmaVoiceSet", menuName = "Fonda/Grandma Voice Set")]
    public class GrandmaVoiceSet : ScriptableObject
    {
        [Serializable]
        public class DishClip
        {
            public RecipeData recipe;
            public AudioClip clip;
        }

        [Tooltip("\"¡A ver, a ver, a trabajar!\", when the shift opens.")]
        [SerializeField] AudioClip opening;
        [Tooltip("She reads each order under her breath: \"a ver… lomito con tomate\".")]
        [SerializeField] List<DishClip> orders = new List<DishClip>();
        [Tooltip("When the regular takes too long, she remembers his usual: \"¿qué era lo de don Pepe?… ¡lomito completo!\".")]
        [SerializeField] List<DishClip> hints = new List<DishClip>();
        [Tooltip("She celebrates a combo (one at random, never the same twice in a row).")]
        [SerializeField] List<AudioClip> combos = new List<AudioClip>();
        [Tooltip("She is glad when a tip goes into the jar.")]
        [SerializeField] List<AudioClip> tips = new List<AudioClip>();
        [Tooltip("She grumbles when a coin is thrown at a customer.")]
        [SerializeField] List<AudioClip> coinsThrown = new List<AudioClip>();
        [Tooltip("Sauce on a customer who leaves little: \"¡pa' que aprenda!\".")]
        [SerializeField] AudioClip sauceBadTip;
        [Tooltip("Sauce on any other customer: \"¡ay, se me resbaló!\".")]
        [SerializeField] AudioClip sauceSlip;
        [Tooltip("Seconds the regular waits before the grandma remembers what he wants.")]
        [SerializeField, Min(0f)] float hintAfterSeconds = 6f;
        [Tooltip("Master volume of her voice.")]
        [SerializeField, Range(0f, 1f)] float volume = 1f;

        public AudioClip Opening => opening;
        public IReadOnlyList<DishClip> Orders => orders;
        public IReadOnlyList<DishClip> Hints => hints;
        public IReadOnlyList<AudioClip> Combos => combos;
        public IReadOnlyList<AudioClip> Tips => tips;
        public IReadOnlyList<AudioClip> CoinsThrown => coinsThrown;
        public AudioClip SauceBadTip => sauceBadTip;
        public AudioClip SauceSlip => sauceSlip;
        public float HintAfterSeconds => hintAfterSeconds;
        public float Volume => volume;

        public AudioClip OrderFor(RecipeData recipe) => Find(orders, recipe);
        public AudioClip HintFor(RecipeData recipe) => Find(hints, recipe);

        static AudioClip Find(List<DishClip> list, RecipeData recipe)
        {
            if (recipe == null) return null;
            foreach (var entry in list)
                if (entry != null && entry.recipe == recipe) return entry.clip;
            return null;
        }
    }
}
