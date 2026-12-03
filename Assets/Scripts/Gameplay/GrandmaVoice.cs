using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fonda
{
    /// <summary>
    /// The grandma's voice (S7, GDD §5): audio only, no animation. She opens the shift, reads each order under her
    /// breath, celebrates combos, is glad about tips, grumbles at a thrown coin, answers sauce and thrown food with a wink and, when the
    /// regular takes too long, remembers his usual. Lines never pile up: <see cref="VoiceRule"/> decides who wins. It only
    /// listens; nothing in the game depends on it.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class GrandmaVoice : MonoBehaviour
    {
        [SerializeField] GrandmaVoiceSet voiceSet;
        [SerializeField] FondaClock clock;
        [SerializeField] CustomerSpawner spawner;
        [SerializeField] ShiftManager shift;
        [SerializeField] TipJar tipJar;
        [Tooltip("The bar seats: each one tells when a customer's order opens.")]
        [SerializeField] BarSeat[] seats = Array.Empty<BarSeat>();

        AudioSource source;
        int currentPriority;
        float busyUntil;
        bool subscribed;
        readonly List<Action<RecipeData>> orderHandlers = new List<Action<RecipeData>>();
        readonly Dictionary<Customer, float> waited = new Dictionary<Customer, float>();
        readonly HashSet<Customer> hinted = new HashSet<Customer>();
        readonly Dictionary<VoiceLine, int> lastVariant = new Dictionary<VoiceLine, int>();

        /// <summary>A line started playing.</summary>
        public event Action<VoiceLine, AudioClip> Said;

        public GrandmaVoiceSet VoiceSet => voiceSet;
        public bool IsSpeaking => Time.time < busyUntil;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f; // her own voice, in the player's head
        }

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            if (clock != null) clock.Started += OnShiftStarted;
            if (spawner != null)
            {
                spawner.CustomerSauced += OnSauced;
                spawner.CustomerFoodHit += OnSauced; // thrown food gets the same wink as sauce
                spawner.CustomerCoinThrown += OnCoinThrown;
                spawner.CustomerLeft += OnCustomerLeft;
            }
            if (shift != null) shift.Delivered += OnDelivered;
            if (tipJar != null) tipJar.TipBanked += OnTipBanked;
            orderHandlers.Clear();
            foreach (var seat in seats)
            {
                var s = seat;
                Action<RecipeData> handler = order => OnOrderOpened(s, order);
                orderHandlers.Add(handler);
                if (s != null) s.OrderOpened += handler;
            }
        }

        void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            if (clock != null) clock.Started -= OnShiftStarted;
            if (spawner != null)
            {
                spawner.CustomerSauced -= OnSauced;
                spawner.CustomerFoodHit -= OnSauced;
                spawner.CustomerCoinThrown -= OnCoinThrown;
                spawner.CustomerLeft -= OnCustomerLeft;
            }
            if (shift != null) shift.Delivered -= OnDelivered;
            if (tipJar != null) tipJar.TipBanked -= OnTipBanked;
            for (int i = 0; i < seats.Length && i < orderHandlers.Count; i++)
                if (seats[i] != null) seats[i].OrderOpened -= orderHandlers[i];
            orderHandlers.Clear();
        }

        /// <summary>The regular takes a while: once he has waited long enough, she remembers his usual (once per customer).</summary>
        void Update()
        {
            if (voiceSet == null) return;
            foreach (var seat in seats)
            {
                var customer = seat != null ? seat.Occupant : null; // only the seated wait for their dish
                if (customer == null || customer.Cycle == null || customer.Cycle.State != CustomerState.Waiting) continue;
                if (!HasOwnTitle(customer) || hinted.Contains(customer)) continue;
                waited.TryGetValue(customer, out float seconds);
                seconds += Time.deltaTime;
                waited[customer] = seconds;
                if (!VoiceRule.HintDue(seconds, voiceSet.HintAfterSeconds, false)) continue;
                hinted.Add(customer);
                Say(VoiceLine.Hint, voiceSet.HintFor(customer.Order));
            }
        }

        // ---- Events. The public ones are what the listeners call, so they can also be driven from a test.

        void OnShiftStarted() => Say(VoiceLine.Opening, voiceSet != null ? voiceSet.Opening : null);

        /// <summary>She reads the order, unless it is the regular's: he does not say what he wants, and she remembers it later.</summary>
        void OnOrderOpened(BarSeat seat, RecipeData order)
        {
            if (voiceSet == null) return;
            if (seat != null && seat.Occupant != null && HasOwnTitle(seat.Occupant)) return;
            Say(VoiceLine.Order, voiceSet.OrderFor(order));
        }

        /// <summary>From the second fast delivery in a row she celebrates.</summary>
        public void OnDelivered(Customer customer, int combo)
        {
            if (voiceSet == null || combo < 2) return;
            Say(VoiceLine.Combo, PickFrom(VoiceLine.Combo, voiceSet.Combos));
        }

        /// <summary>A coin into the jar. Not at the closing of the shift, when the leftovers are added all at once.</summary>
        public void OnTipBanked(int value, int total)
        {
            if (voiceSet == null || (shift != null && shift.Closed)) return;
            Say(VoiceLine.Tip, PickFrom(VoiceLine.Tip, voiceSet.Tips));
        }

        public void OnCoinThrown(Customer customer)
        {
            if (voiceSet == null) return;
            Say(VoiceLine.Coin, PickFrom(VoiceLine.Coin, voiceSet.CoinsThrown));
        }

        /// <summary>
        /// Sauce or thrown food on a customer who leaves little: "¡pa' que aprenda!"; on anyone else: "¡ay, se me resbaló!".
        /// </summary>
        public void OnSauced(Customer customer, SauceReaction reaction)
        {
            if (voiceSet == null) return;
            bool little = customer != null && customer.Profile != null && customer.Profile.LeavesLittle;
            Say(VoiceLine.Sauce, little ? voiceSet.SauceBadTip : voiceSet.SauceSlip);
        }

        void OnCustomerLeft(Customer customer)
        {
            waited.Remove(customer);
            hinted.Remove(customer);
        }

        // ---- Playing.

        /// <summary>Plays the line unless she is saying something at least as important. True when it started.</summary>
        public bool Say(VoiceLine line, AudioClip clip)
        {
            if (clip == null || source == null) return false;
            int priority = VoiceRule.PriorityOf(line);
            if (!VoiceRule.CanPlay(IsSpeaking, currentPriority, priority)) return false;
            source.Stop();
            source.volume = voiceSet != null ? voiceSet.Volume : 1f;
            source.clip = clip;
            source.Play();
            currentPriority = priority;
            busyUntil = Time.time + clip.length;
            Debug.Log("[GrandmaVoice] " + line + ": " + clip.name);
            Said?.Invoke(line, clip);
            return true;
        }

        AudioClip PickFrom(VoiceLine line, IReadOnlyList<AudioClip> clips)
        {
            lastVariant.TryGetValue(line, out int last);
            if (!lastVariant.ContainsKey(line)) last = -1;
            int index = VoiceRule.PickVariant(clips.Count, last, UnityEngine.Random.value);
            if (index < 0) return null;
            lastVariant[line] = index;
            return clips[index];
        }

        static bool HasOwnTitle(Customer customer) =>
            customer != null && customer.Profile != null && !string.IsNullOrEmpty(customer.Profile.OrderTitle);
    }
}
