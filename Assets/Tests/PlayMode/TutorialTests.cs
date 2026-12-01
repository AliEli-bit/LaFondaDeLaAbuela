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
    /// <summary>The recipe notebook and the tutorial of scene 1, with a customer placed by hand at the center seat.</summary>
    public class TutorialTests
    {
        const string ScenePath = "Assets/Scenes/Fonda.unity";

        RecipeBook book;
        GrandmaTutorial tutorial;
        BarSeat seat;
        Tray tray;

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

            book = Object.FindFirstObjectByType<RecipeBook>();
            tutorial = Object.FindFirstObjectByType<GrandmaTutorial>();
            tray = Object.FindObjectsByType<Tray>(FindObjectsSortMode.None).First(t => t.name == "Tray Center");
            seat = Object.FindObjectsByType<BarSeat>(FindObjectsSortMode.None).First(s => s.Tray == tray);
        }

        Customer Seat(string recipe, float patience, float eat)
        {
            var order = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Data/Recipes/" + recipe + ".asset");
            var prefab = AssetDatabase.LoadAssetAtPath<Customer>("Assets/Prefabs/Customer.prefab");
            var customer = Object.Instantiate(prefab, seat.SeatPoint.position, seat.SeatPoint.rotation);
            seat.Claim(customer);
            customer.Init(order, seat, seat.SeatPoint.position, patience, eat);
            return customer;
        }

        GameObject Drop(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ingredients/" + prefabName + ".prefab");
            return Object.Instantiate(prefab, tray.transform.position + new Vector3(0f, 0.18f, 0f), Quaternion.identity);
        }

        static IEnumerator Settle()
        {
            for (int i = 0; i < 90; i++) yield return new WaitForFixedUpdate();
        }

        // Frames run much faster than real time in the test runner, so wait by seconds, not by frame counts.
        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            for (float t = 0f; t < seconds && !condition(); t += Time.deltaTime) yield return null;
        }

        [UnityTest]
        public IEnumerator Tutorial_FollowsTheFirstCustomer_FromTheOrderToTheJar_ThenShowsTheMenu()
        {
            Assert.IsNotNull(book, "the scene has the notebook");
            Assert.IsNotNull(tutorial, "the scene has the tutorial");
            Assert.AreEqual(TutorialStep.WaitingForCustomer, tutorial.Step);
            Assert.AreEqual("¡A ver, a ver, a trabajar!", book.Heading);

            var customer = Seat("HamburguesaSola", 600f, 4f); // eats long enough to see the "delivered" page
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 5f);
            Assert.AreEqual(TutorialStep.Assemble, tutorial.Step, "the customer sat down and ordered");
            Assert.AreEqual("Hamburguesa sola", book.Heading, "the notebook shows the dish");
            Assert.AreEqual(1, book.StepIconCount, "drawn with its ingredient");
            Assert.IsFalse(book.ShowingMenu);

            // Something not ordered: the notebook marks what is left over.
            var papas = Drop("Papas");
            yield return Settle();
            Assert.AreEqual(1, book.ExtraIconCount, "the extra ingredient is marked");
            StringAssert.Contains("Sacalo", book.Line);

            var manager = Object.FindFirstObjectByType<XRInteractionManager>();
            var hand = new GameObject("Test Hand").AddComponent<XRDirectInteractor>();
            yield return null;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)papas.GetComponent<XRGrabInteractable>());
            yield return null;
            Assert.AreEqual(0, book.ExtraIconCount, "the mark goes away when it is taken out");
            Object.Destroy(hand.gameObject);
            Object.Destroy(papas); // it would fall back on the tray otherwise
            yield return null;

            Drop("Medallon");
            // Check every frame: the customer may already be eating by the time a fixed-step wait ends.
            string deliveredHeading = null;
            for (float t = 0f; t < 8f && tutorial.Step == TutorialStep.Assemble; t += Time.deltaTime) yield return null;
            if (tutorial.Step == TutorialStep.Delivered) deliveredHeading = book.Heading;
            Assert.AreEqual(TutorialStep.Delivered, tutorial.Step, "the dish is delivered");
            Assert.AreEqual("¡Listo!", deliveredHeading);

            yield return WaitUntil(() => tutorial.Step == TutorialStep.Collect, 8f); // eats, then leaves coins
            Assert.AreEqual(TutorialStep.Collect, tutorial.Step, "the customer left coins");
            Assert.AreEqual("A cobrar", book.Heading);

            var coin = Object.FindFirstObjectByType<TipCoin>();
            Assert.IsNotNull(coin, "there are coins to pick up");
            Assert.IsTrue(Object.FindFirstObjectByType<TipJar>().Deposit(coin));
            Assert.AreEqual(TutorialStep.Done, tutorial.Step, "the first tip in the jar ends the tutorial");
            Assert.IsTrue(book.ShowingMenu, "the notebook stays open on the menu");
        }

        [UnityTest]
        public IEnumerator Tutorial_GoesBackToWaiting_WhenTheCustomerLeavesWithoutItsDish()
        {
            var customer = Seat("HamburguesaSola", 1f, 1f); // patience runs out
            yield return WaitUntil(() => tutorial.Step == TutorialStep.Assemble, 5f);
            Assert.AreEqual(TutorialStep.Assemble, tutorial.Step);

            yield return WaitUntil(() => tutorial.Step == TutorialStep.WaitingForCustomer, 8f);
            Assert.AreEqual(TutorialStep.WaitingForCustomer, tutorial.Step, "the next customer starts the tutorial again");
            Assert.AreEqual("¡A ver, a ver, a trabajar!", book.Heading);
            Object.Destroy(customer.gameObject);
        }

        [UnityTest]
        public IEnumerator Menu_ShowsEveryDish_WithItsIngredients()
        {
            var menu = Object.FindFirstObjectByType<CustomerSpawner>().Menu;
            book.ShowMenu(menu);
            yield return null;

            Assert.IsTrue(book.ShowingMenu);
            var names = book.GetComponentsInChildren<TMPro.TextMeshPro>(false)
                .Select(t => t.text).Where(t => menu.Any(m => m.DisplayName == t)).ToList();
            Assert.AreEqual(menu.Count, names.Count, "every dish is named on the page");
            int icons = book.GetComponentsInChildren<MeshFilter>(false).Count(f => f.name == "Model"); // the page quads are not icons
            Assert.AreEqual(menu.Sum(m => m.Ingredients.Count), icons, "and drawn with its ingredients");
        }
    }
}
#endif
