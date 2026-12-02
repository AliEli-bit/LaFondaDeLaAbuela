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
    /// <summary>The sauce bottles: squirting at a customer, the stain, the first-squirt rule and going back home.</summary>
    public class SauceTests
    {
        const string ScenePath = "Assets/Scenes/Fonda.unity";

        BarSeat seat;
        SauceBottle ketchup, mustard;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = true; // OpenXR logs errors without a headset
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            foreach (var spawner in Object.FindObjectsByType<CustomerSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var shift in Object.FindObjectsByType<ShiftManager>(FindObjectsSortMode.None)) shift.enabled = false;
            foreach (var customer in Object.FindObjectsByType<Customer>(FindObjectsSortMode.None)) Object.Destroy(customer.gameObject);
            yield return null;

            var tray = Object.FindObjectsByType<Tray>(FindObjectsSortMode.None).First(t => t.name == "Tray Center");
            seat = Object.FindObjectsByType<BarSeat>(FindObjectsSortMode.None).First(s => s.Tray == tray);
            var bottles = Object.FindObjectsByType<SauceBottle>(FindObjectsSortMode.None);
            ketchup = bottles.First(b => b.name.StartsWith("Ketchup"));
            mustard = bottles.First(b => b.name.StartsWith("Mustard"));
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

        /// <summary>Holds the bottle in the air in front of the customer, its tip pointing at the customer's chest.</summary>
        static void Aim(SauceBottle bottle, Customer customer)
        {
            var body = bottle.GetComponent<Rigidbody>();
            body.isKinematic = true;
            var chest = customer.transform.position + Vector3.up * 0.9f;
            var from = chest + customer.transform.forward * -0.5f; // between the customer and the bar, like the player's hand
            bottle.transform.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, (chest - from).normalized));
        }

        [UnityTest]
        public IEnumerator Bottles_AreGrabbable_AndNeverTakenByTheTray()
        {
            Assert.IsNotNull(ketchup.GetComponent<XRGrabInteractable>());
            Assert.IsNotNull(mustard.GetComponent<XRGrabInteractable>());
            var sockets = Object.FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.IsNotEmpty(sockets, "the trays have slots");
            int filters = 0;
            foreach (var socket in sockets)
            {
                foreach (var f in socket.GetComponents<IngredientOnlySocketFilter>())
                {
                    filters++;
                    Assert.IsFalse(f.Process((IXRSelectInteractor)socket, ketchup.GetComponent<XRGrabInteractable>()), "sauce never enters a slot");
                    Assert.IsFalse(f.Process((IXRSelectInteractor)socket, mustard.GetComponent<XRGrabInteractable>()), "nor does the mustard");
                }
            }
            Assert.AreEqual(sockets.Length, filters, "every slot only takes ingredients");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Squirt_AtAnAnnoyedCustomer_CostsPatienceAndTip_OnlyTheFirstTime()
        {
            var customer = SeatCustomer("Stingy");
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            Assert.AreEqual(CustomerState.Waiting, customer.Cycle.State);
            yield return new WaitForSeconds(0.2f);

            int sauced = 0;
            SauceReaction seen = SauceReaction.Likes;
            customer.Sauced += (_, r) => { sauced++; seen = r; };
            float before = customer.Cycle.Patience;
            Aim(ketchup, customer);
            ketchup.GetComponent<XRGrabInteractable>().activated.Invoke(new ActivateEventArgs()); // the trigger press
            yield return null;

            Assert.AreEqual(1, sauced, "the squirt landed on the customer");
            Assert.AreEqual(SauceReaction.VeryAnnoyed, seen);
            Assert.AreEqual(before - 0.4f * customer.Cycle.MaxPatience, customer.Cycle.Patience, 0.5f, "-40 % of the patience");
            Assert.AreEqual(0.5f, customer.TipMultiplier, 1e-4f);
            Assert.IsTrue(customer.HasBeenSauced);
            Assert.IsNotEmpty(Object.FindObjectsByType<SauceStain>(FindObjectsSortMode.None), "it left a stain");

            // A second squirt only gets the reaction: the effects do not stack.
            yield return new WaitForSeconds(0.5f);
            float afterFirst = customer.Cycle.Patience;
            Aim(mustard, customer);
            Assert.IsTrue(mustard.Squirt());
            yield return null;
            Assert.AreEqual(1, sauced, "only the first squirt counts");
            Assert.AreEqual(afterFirst, customer.Cycle.Patience, 0.5f);
            Assert.AreEqual(0.5f, customer.TipMultiplier, 1e-4f);
            Assert.AreEqual(2, Object.FindObjectsByType<SauceStain>(FindObjectsSortMode.None).Length);
        }

        [UnityTest]
        public IEnumerator Squirt_AtAPleasedCustomer_RaisesTheTip_AndNeverPastTheMaxPatience()
        {
            var customer = SeatCustomer("Child");
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            yield return new WaitForSeconds(0.2f);
            Aim(ketchup, customer);
            Assert.IsTrue(ketchup.Squirt());
            yield return null;

            Assert.AreEqual(1.25f, customer.TipMultiplier, 1e-4f);
            Assert.LessOrEqual(customer.Cycle.Patience, customer.Cycle.MaxPatience);
        }

        [UnityTest]
        public IEnumerator Squirt_AtTheBar_LeavesAStain_AndNoCustomerIsAffected()
        {
            var customer = SeatCustomer("Office");
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            ketchup.GetComponent<Rigidbody>().isKinematic = true;
            ketchup.transform.SetPositionAndRotation(new Vector3(-0.5f, 1.2f, 0.5f), Quaternion.FromToRotation(Vector3.up, Vector3.down));
            Vector3 landed = default;
            Customer hit = customer;
            ketchup.Squirted += (_, point, c) => { landed = point; hit = c; };

            Assert.IsTrue(ketchup.Squirt());
            yield return null;

            Assert.IsNull(hit, "nobody was hit");
            Assert.AreEqual(0.9f, landed.y, 0.02f, "it landed on the bar");
            Assert.IsFalse(customer.HasBeenSauced);
            Assert.AreEqual(1f, customer.TipMultiplier, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Squirt_HasACooldown()
        {
            Assert.IsTrue(ketchup.Squirt());
            Assert.IsFalse(ketchup.Squirt(), "it cannot be squeezed again at once");
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(ketchup.Squirt());
        }

        [UnityTest]
        public IEnumerator FallenBottle_GoesBackToItsPlace_Upright()
        {
            var home = ketchup.HomePosition;
            var body = ketchup.GetComponent<Rigidbody>();
            body.isKinematic = false;
            ketchup.transform.SetPositionAndRotation(home + new Vector3(0f, -3f, 0f), Quaternion.Euler(90f, 0f, 0f));
            body.position = ketchup.transform.position;
            yield return new WaitForSeconds(0.3f);

            Assert.Less((ketchup.transform.position - home).magnitude, 0.05f, "it came back");
            Assert.Less(Vector3.Angle(ketchup.transform.up, Vector3.up), 5f, "and stands up");
        }

        [UnityTest]
        public IEnumerator BottleLeftElsewhereOnTheBar_AlsoGoesBack_AfterAWhile()
        {
            var home = ketchup.HomePosition;
            var body = ketchup.GetComponent<Rigidbody>();
            body.isKinematic = true;
            ketchup.transform.position = home + new Vector3(0.3f, 0f, 0.1f);
            yield return new WaitForSeconds(1f);
            Assert.Greater((ketchup.transform.position - home).magnitude, 0.2f, "not yet: the player may still be using it");

            yield return WaitUntil(() => (ketchup.transform.position - home).magnitude < 0.05f, 4f);
            Assert.Less((ketchup.transform.position - home).magnitude, 0.05f, "after a few seconds it is back");
        }
    }
}
#endif
