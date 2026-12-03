#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Fonda.Tests
{
    /// <summary>
    /// An ingredient thrown at a customer: it reacts by its type, like with sauce. Only the first hit changes its
    /// patience and tip; a gentle touch or an ingredient still in the hand does nothing.
    /// </summary>
    public class FoodTests
    {
        const string ScenePath = "Assets/Scenes/Fonda.unity";

        BarSeat seat;
        ShiftManager shift;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = true; // OpenXR logs errors without a headset
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            foreach (var spawner in Object.FindObjectsByType<CustomerSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var manager in Object.FindObjectsByType<ShiftManager>(FindObjectsSortMode.None)) manager.enabled = false;
            foreach (var customer in Object.FindObjectsByType<Customer>(FindObjectsSortMode.None)) Object.Destroy(customer.gameObject);
            yield return null;

            var tray = Object.FindObjectsByType<Tray>(FindObjectsSortMode.None).First(t => t.name == "Tray Center");
            seat = Object.FindObjectsByType<BarSeat>(FindObjectsSortMode.None).First(s => s.Tray == tray);
            shift = Object.FindFirstObjectByType<ShiftManager>();
        }

        Customer SeatCustomer(string type, float patience = 40f)
        {
            var profile = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Data/Customers/" + type + ".asset");
            var order = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Data/Recipes/HamburguesaSola.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<Customer>("Assets/Prefabs/Customer.prefab");
            var customer = Object.Instantiate(prefab, seat.SeatPoint.position, seat.SeatPoint.rotation);
            seat.Claim(customer);
            customer.Init(order, seat, seat.SeatPoint.position, patience, 5f, profile);
            return customer;
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            for (float t = 0f; t < seconds && !condition(); t += Time.deltaTime) yield return null;
        }

        static IEnumerator SeatedAndWaiting(Customer customer)
        {
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            Assert.AreEqual(CustomerState.Waiting, customer.Cycle.State);
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>The point the throws aim at: the customer's upper body.</summary>
        static Vector3 Chest(Customer customer)
        {
            var box = customer.HitBox.bounds;
            return new Vector3(box.center.x, box.max.y - 0.2f, box.center.z);
        }

        /// <summary>Throws an ingredient at the customer's upper body.</summary>
        static GameObject Throw(string ingredient, Customer customer, float speed)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ingredients/" + ingredient + ".prefab");
            var target = Chest(customer);
            // From the customer's side, clear of the trays, whose slots would catch an ingredient released over them.
            var from = target + Vector3.left * 0.5f;
            var food = Object.Instantiate(prefab, from, Quaternion.identity);
            var body = food.GetComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = (target - from).normalized * speed;
            return food;
        }

        [UnityTest]
        public IEnumerator ThrownFood_AtAnAnnoyedCustomer_CostsPatienceAndTip_OnlyTheFirstTime()
        {
            var customer = SeatCustomer("Stingy");
            yield return SeatedAndWaiting(customer);

            int hits = 0;
            SauceReaction seen = SauceReaction.Likes;
            customer.FoodHit += (_, r) => { hits++; seen = r; };
            float before = customer.Cycle.Patience;

            var food = Throw("Lomito", customer, 4f);
            yield return WaitUntil(() => hits > 0, 2f);

            Assert.AreEqual(1, hits, "the lomito hit the customer");
            Assert.AreEqual(SauceReaction.VeryAnnoyed, seen);
            Assert.AreEqual(before - 0.4f * customer.Cycle.MaxPatience, customer.Cycle.Patience, 0.5f, "-40 % of the patience");
            Assert.AreEqual(0.5f, customer.TipMultiplier, 1e-4f);
            Assert.IsTrue(customer.HasBeenHitByFood);
            Assert.IsFalse(customer.HasBeenSauced, "food is not sauce");
            yield return null;
            Assert.IsTrue(food != null, "the ingredient is not destroyed: it bounces off");

            // A second hit only gets the reaction: the effects do not stack.
            yield return new WaitForSeconds(0.5f);
            float afterFirst = customer.Cycle.Patience;
            Throw("Tomate", customer, 4f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(1, hits, "only the first hit counts");
            Assert.Greater(customer.Cycle.Patience, afterFirst - 2f, "patience only ran its own course");
            Assert.AreEqual(0.5f, customer.TipMultiplier, 1e-4f);
        }

        [UnityTest]
        public IEnumerator ThrownFood_AtAPleasedCustomer_RaisesTheTip_AndNeverPastTheMaxPatience()
        {
            var customer = SeatCustomer("Child");
            yield return SeatedAndWaiting(customer);
            int hits = 0;
            customer.FoodHit += (_, r) => hits++;

            Throw("Papas", customer, 4f);
            yield return WaitUntil(() => hits > 0, 2f);

            Assert.AreEqual(1, hits);
            Assert.AreEqual(1.25f, customer.TipMultiplier, 1e-4f);
            Assert.LessOrEqual(customer.Cycle.Patience, customer.Cycle.MaxPatience);
        }

        [UnityTest]
        public IEnumerator ThrownFood_AtAnIndifferentCustomer_OnlyGetsTheReaction()
        {
            var customer = SeatCustomer("Grandpa");
            yield return SeatedAndWaiting(customer);
            int hits = 0;
            customer.FoodHit += (_, r) => hits++;
            float before = customer.Cycle.Patience;

            Throw("Queso", customer, 4f);
            yield return WaitUntil(() => hits > 0, 2f);

            Assert.AreEqual(1, hits, "it still reacts");
            Assert.AreEqual(1f, customer.TipMultiplier, 1e-4f);
            Assert.Greater(customer.Cycle.Patience, before - 2.5f, "patience only ran its own course");
        }

        [UnityTest]
        public IEnumerator FoodSetDownGently_AgainstACustomer_IsNotAThrow()
        {
            var customer = SeatCustomer("Office");
            yield return SeatedAndWaiting(customer);
            int hits = 0;
            customer.FoodHit += (_, r) => hits++;

            var food = Throw("Lechuga", customer, 0.4f);
            yield return new WaitForSeconds(1.5f);

            Assert.AreEqual(0, hits, "too slow to be a throw");
            Assert.IsFalse(customer.HasBeenHitByFood);
            Assert.AreEqual(1f, customer.TipMultiplier, 1e-4f);
            Assert.IsTrue(food != null);
        }

        [UnityTest]
        public IEnumerator FoodStillInTheHand_PushedIntoACustomer_DoesNothing()
        {
            var customer = SeatCustomer("Office");
            yield return SeatedAndWaiting(customer);
            int hits = 0;
            customer.FoodHit += (_, r) => hits++;

            var manager = Object.FindFirstObjectByType<XRInteractionManager>();
            var handGo = new GameObject("Test Hand");
            handGo.AddComponent<SphereCollider>().isTrigger = true;
            var handBody = handGo.AddComponent<Rigidbody>();
            handBody.isKinematic = true;
            var hand = handGo.AddComponent<XRDirectInteractor>();
            yield return null;

            var target = Chest(customer);
            var from = target + Vector3.left * 0.5f; // clear of the trays, as in Throw
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ingredients/Medallon.prefab");
            var food = Object.Instantiate(prefab, from, Quaternion.identity);
            handGo.transform.position = from;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)food.GetComponent<XRGrabInteractable>());
            yield return null;
            Assert.IsTrue(food.GetComponent<XRGrabInteractable>().isSelected, "the grandma holds it");

            // She shoves it into the customer fast without letting go.
            for (int f = 0; f < 10; f++)
            {
                handGo.transform.position = Vector3.Lerp(from, target, (f + 1) / 10f);
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(0.3f);

            Assert.AreEqual(0, hits, "food in the hand is not thrown");
            Assert.IsFalse(customer.HasBeenHitByFood);
            Object.Destroy(handGo);
        }

        [UnityTest]
        public IEnumerator FoodHit_BeforeTheCustomerSits_DoesNothing()
        {
            var profile = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Data/Customers/Stingy.asset");
            var order = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Data/Recipes/HamburguesaSola.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<Customer>("Assets/Prefabs/Customer.prefab");
            var from = seat.SeatPoint.position + new Vector3(0f, 0f, 2f);
            var customer = Object.Instantiate(prefab, from, Quaternion.identity);
            seat.Claim(customer);
            customer.Init(order, seat, from, 40f, 5f, profile);
            int hits = 0;
            customer.FoodHit += (_, r) => hits++;
            yield return null;

            Assert.AreEqual(CustomerState.Arriving, customer.Cycle.State);
            customer.ReceiveFood(); // still walking in
            Assert.AreEqual(0, hits);
            Assert.IsFalse(customer.HasBeenHitByFood);
            Assert.AreEqual(1f, customer.TipMultiplier, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Sauce_AndFood_EachCountOnce_AndTheirTipEffectsAddUp()
        {
            var customer = SeatCustomer("Tourist");
            yield return SeatedAndWaiting(customer);

            customer.ReceiveSauce();
            Assert.AreEqual(1.25f, customer.TipMultiplier, 1e-4f);
            customer.ReceiveFood();
            Assert.AreEqual(1.25f * 1.25f, customer.TipMultiplier, 1e-4f, "two different jokes");
            customer.ReceiveFood();
            customer.ReceiveSauce();
            Assert.AreEqual(1.25f * 1.25f, customer.TipMultiplier, 1e-4f, "but each one only once");
            Assert.IsTrue(customer.HasBeenSauced);
            Assert.IsTrue(customer.HasBeenHitByFood);
        }

        [UnityTest]
        public IEnumerator FoodHit_OnAnAnnoyedCustomer_BreaksTheCombo_ButNotOnAPleasedOne()
        {
            Assert.IsNotNull(shift, "the scene has a Shift Manager");

            var worker = SeatCustomer("Worker");
            yield return SeatedAndWaiting(worker);
            worker.FoodHit += shift.OnCustomerHit; // what the spawner forwards
            shift.Combo.Delivered(true);
            shift.Combo.Delivered(true);
            Assert.AreEqual(2, shift.Combo.Count);

            int hits = 0;
            worker.FoodHit += (_, r) => hits++;
            Throw("Medallon", worker, 4f);
            yield return WaitUntil(() => hits > 0, 2f);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(0, shift.Combo.Count, "an annoyed customer breaks the combo");

            // A pleased customer keeps it going.
            shift.Combo.Delivered(true);
            shift.Combo.Delivered(true);
            shift.OnCustomerHit(worker, SauceReaction.Likes);
            Assert.AreEqual(2, shift.Combo.Count);
        }
    }
}
#endif
