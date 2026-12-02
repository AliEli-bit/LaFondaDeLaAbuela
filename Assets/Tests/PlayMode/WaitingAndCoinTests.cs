#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Fonda.Tests
{
    /// <summary>The customer waiting on foot in the peak hour, and the coin thrown at a customer.</summary>
    public class WaitingAndCoinTests
    {
        const string ScenePath = "Assets/Scenes/Fonda.unity";

        CustomerSpawner spawner;
        BarSeat seat;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = true; // OpenXR logs errors without a headset
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            spawner = Object.FindFirstObjectByType<CustomerSpawner>();
            spawner.enabled = false;
            foreach (var shift in Object.FindObjectsByType<ShiftManager>(FindObjectsSortMode.None)) shift.enabled = false;
            foreach (var customer in Object.FindObjectsByType<Customer>(FindObjectsSortMode.None)) Object.Destroy(customer.gameObject);
            yield return null;
            var tray = Object.FindObjectsByType<Tray>(FindObjectsSortMode.None).First(t => t.name == "Tray Center");
            seat = Object.FindObjectsByType<BarSeat>(FindObjectsSortMode.None).First(s => s.Tray == tray);
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            for (float t = 0f; t < seconds && !condition(); t += Time.deltaTime) yield return null;
        }

        Customer NewCustomer(string type, BarSeat toSeat, Vector3 from, float patience = 40f, Transform waitingSpot = null)
        {
            var profile = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Data/Customers/" + type + ".asset");
            var order = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Data/Recipes/HamburguesaSola.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<Customer>("Assets/Prefabs/Customer.prefab");
            var customer = Object.Instantiate(prefab, from, Quaternion.identity);
            toSeat?.Claim(customer);
            customer.Init(order, toSeat, from, patience, 5f, profile, waitingSpot);
            return customer;
        }

        [UnityTest]
        public IEnumerator StandingCustomer_WaitsAtTheSpot_WithItsPatienceStill_UntilItGetsASeat()
        {
            Assert.IsNotNull(spawner.WaitingSpot, "the scene has a waiting spot");
            var spot = spawner.WaitingSpot;
            var customer = NewCustomer("Office", null, spot.position + new Vector3(0f, 0f, 1.2f), 40f, spot);

            yield return WaitUntil(() => (customer.transform.position - spot.position).sqrMagnitude < 0.01f, 5f);
            Assert.Less((customer.transform.position - spot.position).magnitude, 0.1f, "it walked to the spot");
            Assert.IsTrue(customer.IsStandingByTheDoor);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(customer.Cycle.MaxPatience, customer.Cycle.Patience, 1e-4f, "patience does not run while standing");
            Assert.AreEqual(CustomerState.Arriving, customer.Cycle.State);

            Assert.IsTrue(seat.Claim(customer));
            customer.AssignSeat(seat);
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 6f);
            Assert.AreEqual(CustomerState.Waiting, customer.Cycle.State, "it walked to the seat and sat");
            Assert.IsFalse(customer.IsStandingByTheDoor);
            yield return new WaitForSeconds(1f);
            Assert.Less(customer.Cycle.Patience, customer.Cycle.MaxPatience, "now its patience runs");
        }

        [UnityTest]
        public IEnumerator StandingCustomer_TakesSauce_ItsTipChanges_ButItsPatienceStaysStill()
        {
            var spot = spawner.WaitingSpot;
            var customer = NewCustomer("Office", null, spot.position, 40f, spot); // the office worker is annoyed by sauce
            SauceReaction? reported = null;
            customer.Sauced += (_, how) => reported = how;
            yield return null;
            Assert.IsTrue(customer.IsStandingByTheDoor);

            customer.ReceiveSauce();

            Assert.IsTrue(customer.HasBeenSauced, "a customer on foot takes the squirt too");
            Assert.AreEqual(SauceReaction.Annoyed, reported);
            Assert.AreEqual(SauceRule.AnnoyedTip, customer.TipMultiplier, 1e-4f);
            Assert.AreEqual(customer.Cycle.MaxPatience, customer.Cycle.Patience, 1e-4f, "no patience runs on foot, so none is lost");
            Object.Destroy(customer.gameObject);
        }

        [UnityTest]
        public IEnumerator PeakHour_TheFourthCustomerWaitsOnFoot_AndTakesTheFirstSeatThatFrees()
        {
            // A shift that is peak hour from the start, with quick arrivals and a lot of patience.
            var settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DifficultySettings>("Assets/Data/DifficultySettings.asset"));
            var so = new SerializedObject(settings);
            so.FindProperty("openingSeconds").floatValue = 0f;
            so.FindProperty("normalSeconds").floatValue = 0f;
            so.FindProperty("rushSeconds").floatValue = 120f;
            so.FindProperty("firstArrivalSeconds").floatValue = 0.1f;
            so.FindProperty("intervalStart").floatValue = 0.4f;
            so.FindProperty("intervalEnd").floatValue = 0.4f;
            so.FindProperty("patienceStart").floatValue = 500f;
            so.FindProperty("patienceEnd").floatValue = 500f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var clockObject = new GameObject("Test Clock");
            clockObject.SetActive(false); // Awake runs once the settings are in
            var clock = clockObject.AddComponent<FondaClock>();
            var clockSo = new SerializedObject(clock);
            clockSo.FindProperty("settings").objectReferenceValue = settings;
            clockSo.ApplyModifiedPropertiesWithoutUndo();
            clockObject.SetActive(true);
            var spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("clock").objectReferenceValue = clock;
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();
            spawner.enabled = true;

            yield return WaitUntil(() => spawner.Waiting.Count == 1, 12f);
            Assert.AreEqual(ShiftPhase.Rush, clock.Phase);
            Assert.AreEqual(1, spawner.Waiting.Count, "the fourth customer waits on foot");
            Assert.AreEqual(4, spawner.Active.Count);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(1, spawner.Waiting.Count, "and no fifth one comes in");
            Assert.AreEqual(4, spawner.Active.Count);

            var standing = spawner.Waiting[0];
            yield return WaitUntil(() => spawner.Active.Any(c => c != standing && c.Cycle.State == CustomerState.Waiting), 8f);
            var leaving = spawner.Active.First(c => c != standing && c.Cycle.State == CustomerState.Waiting);
            var freed = leaving.Seat;
            leaving.Cycle.AddPatience(-100000f); // runs out of patience and stands up

            yield return WaitUntil(() => standing.Seat != null, 5f);
            Assert.AreSame(freed, standing.Seat, "the customer on foot takes the seat that freed");
            Assert.IsFalse(spawner.Waiting.Contains(standing));
            Object.Destroy(clockObject);
            Object.DestroyImmediate(settings);
        }

        /// <summary>Throws a coin at the customer's upper body from the player's side of the bar.</summary>
        static TipCoin ThrowCoin(Customer customer, float speed)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<TipCoin>("Assets/Prefabs/TipCoin.prefab");
            var box = customer.HitBox.bounds;
            var target = new Vector3(box.center.x, box.max.y - 0.2f, box.center.z);
            var from = target + Vector3.back * 0.5f; // between the bar and the customer, over the bar top
            var coin = Object.Instantiate(prefab, from, Quaternion.identity);
            coin.GetComponent<Rigidbody>().useGravity = false;
            coin.GetComponent<Rigidbody>().linearVelocity = (target - from).normalized * speed;
            return coin;
        }

        [UnityTest]
        public IEnumerator ThrownCoin_MakesTheCustomerReact_AndIsLost_WithNothingInReturn()
        {
            var customer = NewCustomer("Office", seat, seat.SeatPoint.position);
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            yield return new WaitForSeconds(0.2f);
            int thrown = 0;
            customer.CoinThrown += _ => thrown++;
            float patience = customer.Cycle.Patience;

            var coin = ThrowCoin(customer, 4f);
            yield return WaitUntil(() => thrown > 0, 2f);

            Assert.AreEqual(1, thrown, "the customer reacted");
            yield return null;
            Assert.IsTrue(coin == null, "the coin is lost");
            Assert.AreEqual(1f, customer.TipMultiplier, 1e-4f, "no tip effect");
            Assert.IsFalse(customer.HasBeenSauced);
            Assert.AreEqual(CustomerState.Waiting, customer.Cycle.State);
            Assert.Greater(customer.Cycle.Patience, patience - 1f, "patience only ran its own course");
        }

        [UnityTest]
        public IEnumerator CoinSetDownGently_AgainstACustomer_IsNotAThrow()
        {
            var customer = NewCustomer("Office", seat, seat.SeatPoint.position);
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            int thrown = 0;
            customer.CoinThrown += _ => thrown++;

            var coin = ThrowCoin(customer, 0.4f);
            yield return new WaitForSeconds(1.5f);

            Assert.AreEqual(0, thrown, "too slow to be a throw");
            Assert.IsTrue(coin != null, "the coin is still there");
        }
    }
}
#endif
