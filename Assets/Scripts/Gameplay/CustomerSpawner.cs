using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Fonda
{
    /// <summary>
    /// Sends customers through the door to the first free seat (S5). The Fonda clock sets the pace (shift S2): the
    /// interval, the patience and the ingredients per order follow <c>t</c>, the limit of customers at once follows the
    /// scene, and no one comes in once the time is up.
    /// </summary>
    public class CustomerSpawner : MonoBehaviour
    {
        [SerializeField] Customer customerPrefab;
        [Tooltip("Seats in the order they are offered: center first, then left, then right.")]
        [SerializeField] BarSeat[] seats;
        [SerializeField] RecipeData[] menu;
        [SerializeField] Transform door;
        [SerializeField] FondaClock clock;
        [Tooltip("Types of customer (customer types S1). Empty: plain customers with a random look.")]
        [SerializeField] CustomerProfile[] profiles = Array.Empty<CustomerProfile>();
        [Tooltip("Where a customer waits on foot when every seat is taken (peak hour). It takes the first seat that frees.")]
        [SerializeField] Transform waitingSpot;

        readonly List<Customer> active = new List<Customer>();
        readonly List<Customer> waiting = new List<Customer>();
        readonly List<bool> occupied = new List<bool>();
        readonly List<int> ingredientCounts = new List<int>();
        float untilNext;

        /// <summary>Raised when a customer walks out the door, served or angry.</summary>
        public event Action<Customer> CustomerLeft;
        public event Action<Customer> CustomerServed;
        public event Action<Customer> CustomerRefused;
        public event Action<Customer> CustomerLeftAngry;
        /// <summary>The first squirt of sauce a customer received, with how it took it.</summary>
        public event Action<Customer, SauceReaction> CustomerSauced;
        /// <summary>The first ingredient thrown at a customer, with how it took it.</summary>
        public event Action<Customer, SauceReaction> CustomerFoodHit;
        public event Action<Customer> CustomerCoinThrown;

        public IReadOnlyList<Customer> Active => active;
        /// <summary>The customers waiting on foot, in the order they came.</summary>
        public IReadOnlyList<Customer> Waiting => waiting;
        public Transform WaitingSpot => waitingSpot;

        /// <summary>The dishes on the menu, in order.</summary>
        public IReadOnlyList<RecipeData> Menu => menu;

        void Start()
        {
            if (customerPrefab == null || door == null || seats == null || seats.Length == 0 || menu == null ||
                menu.Length == 0 || clock == null || clock.Settings == null)
            {
                Debug.LogError("[CustomerSpawner] Missing prefab, door, seats, menu or clock.", this);
                enabled = false;
                return;
            }
            untilNext = clock.Settings.FirstArrivalSeconds;
            foreach (var recipe in menu) ingredientCounts.Add(recipe != null ? recipe.Ingredients.Count : 0);
        }

        void Update()
        {
            SeatWaiting(); // also after the time is up: those already inside still get their seat
            if (clock.HasEnded) return; // time is up: no more arrivals
            untilNext -= Time.deltaTime;
            if (untilNext > 0f) return;

            var settings = clock.Settings;
            var phase = clock.Phase;
            int free = FirstFreeSeat();
            var action = ArrivalRule.Decide(active.Count - waiting.Count, settings.MaxCustomers(phase), free,
                waiting.Count, waitingSpot != null ? settings.MaxWaiting(phase) : 0);
            if (action == ArrivalAction.None) return; // wait until a seat is freed

            float t = clock.T;
            Spawn(action == ArrivalAction.Seat ? seats[free] : null, t);
            untilNext = settings.IntervalAt(t);
        }

        int FirstFreeSeat()
        {
            occupied.Clear();
            foreach (var seat in seats) occupied.Add(seat == null || !seat.IsFree);
            return SeatRule.FirstFree(occupied);
        }

        /// <summary>The customer who has waited longest on foot takes the first seat that frees.</summary>
        void SeatWaiting()
        {
            if (waiting.Count == 0) return;
            int free = FirstFreeSeat();
            if (free < 0) return;
            var customer = waiting[0];
            waiting.RemoveAt(0);
            if (customer == null) return;
            seats[free].Claim(customer);
            customer.AssignSeat(seats[free]);
        }

        /// <summary>A customer to a seat, or null to wait on foot at the waiting spot.</summary>
        void Spawn(BarSeat seat, float t)
        {
            var settings = clock.Settings;
            int target = settings.IngredientsAt(t);
            var profile = PickProfile();
            var candidates = profile != null
                ? CustomerTypeRule.DishCandidates(profile, menu, target)
                : MenuRule.Candidates(ingredientCounts, target);
            var recipe = menu[candidates[Random.Range(0, candidates.Count)]];
            var customer = Instantiate(customerPrefab, door.position, door.rotation);
            seat?.Claim(customer);
            customer.Left += OnCustomerLeft;
            customer.Served += c => CustomerServed?.Invoke(c);
            customer.Refused += c => CustomerRefused?.Invoke(c);
            customer.LeftAngry += c => CustomerLeftAngry?.Invoke(c);
            customer.Sauced += (c, reaction) => CustomerSauced?.Invoke(c, reaction);
            customer.FoodHit += (c, reaction) => CustomerFoodHit?.Invoke(c, reaction);
            customer.CoinThrown += c => CustomerCoinThrown?.Invoke(c);
            float patience = settings.PatienceAt(t), eat = settings.EatSeconds;
            if (profile != null)
            {
                patience = profile.PatienceFor(patience);
                eat = profile.EatFor(eat);
            }
            customer.Init(recipe, seat, door.position, patience, eat, profile, seat == null ? waitingSpot : null);
            active.Add(customer);
            if (seat == null) waiting.Add(customer);
        }

        /// <summary>A type with a dish on the menu, by weight (customer types A4, A5). Null without types.</summary>
        CustomerProfile PickProfile()
        {
            if (profiles == null || profiles.Length == 0) return null;
            int index = CustomerTypeRule.Pick(profiles, CustomerTypeRule.Eligible(profiles, menu), Random.value);
            return index >= 0 ? profiles[index] : null;
        }

        void OnCustomerLeft(Customer customer)
        {
            active.Remove(customer);
            waiting.Remove(customer);
            CustomerLeft?.Invoke(customer);
        }
    }
}
