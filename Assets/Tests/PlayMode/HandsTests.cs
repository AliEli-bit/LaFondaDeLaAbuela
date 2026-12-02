#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Fonda.Tests
{
    /// <summary>The grandma's hands: they replace the controllers and close on what she holds.</summary>
    public class HandsTests
    {
        const string ScenePath = "Assets/Scenes/Fonda.unity";

        GrandmaHand[] hands;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = true; // OpenXR logs errors without a headset
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Object.FindFirstObjectByType<CustomerSpawner>().enabled = false;
            // Without a headset the modality manager keeps the controllers switched off, as it does until a real controller
            // is tracked; here the test plays the part of the tracked controllers.
            var modality = Object.FindFirstObjectByType<XRInputModalityManager>();
            if (modality != null) modality.enabled = false;
            hands = Object.FindObjectsByType<GrandmaHand>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var hand in hands) hand.transform.parent.gameObject.SetActive(true);
            yield return null;
        }

        static float Total(GrandmaHand hand) =>
            new[] { FingerKind.Thumb, FingerKind.Index, FingerKind.Middle, FingerKind.Ring, FingerKind.Little }.Sum(hand.CurlOf);

        [UnityTest]
        public IEnumerator BothControllers_HaveAGrandmaHand_AndNoControllerModel()
        {
            Assert.AreEqual(2, hands.Length);
            foreach (var hand in hands)
            {
                var controller = hand.transform.parent;
                Assert.IsTrue(controller.name.EndsWith("Controller"), controller.name);
                var visual = controller.Find(controller.name + " Visual");
                Assert.IsTrue(visual == null || !visual.gameObject.activeSelf, "the controller model is hidden");
                Assert.IsTrue(hand.GetComponentsInChildren<Renderer>().Length >= 4, "hand, sleeve, cuff and bracelet");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheHand_ClosesWhenSheHoldsSomething_AndOpensWhenSheLetsGo()
        {
            var hand = hands[0];
            var interactor = hand.transform.parent.GetComponentInChildren<NearFarInteractor>(true);
            var manager = Object.FindFirstObjectByType<XRInteractionManager>();
            var grab = Object.FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None).First(g => g.GetComponent<Ingredient>() != null);
            yield return new WaitForSeconds(0.5f);
            float open = Total(hand);

            manager.SelectEnter((IXRSelectInteractor)interactor, (IXRSelectInteractable)grab);
            yield return new WaitForSeconds(0.8f);
            Assert.IsTrue(interactor.hasSelection);
            Assert.Greater(Total(hand), open + 1.5f, "the fingers close around it");
            Assert.AreEqual(1f, hand.CurlOf(FingerKind.Index), 0.05f);

            manager.SelectExit((IXRSelectInteractor)interactor, (IXRSelectInteractable)grab);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(open, Total(hand), 0.15f, "and open again");
        }

        [UnityTest]
        public IEnumerator Fingers_BendTowardsThePalm_NotTheBackOfTheHand()
        {
            var hand = hands[0];
            hand.SetImmediate(0f, 0f);
            var middle = FindFinger(hand, "MiddleDistal");
            var wrist = FindDeep(hand.transform, "Wrist");
            Vector3 open = middle.position;
            hand.SetImmediate(1f, 0f);
            Vector3 closed = middle.position;
            // The palm side is opposite to the back of the hand (the wrist's up).
            Vector3 palmSide = -Vector3.ProjectOnPlane(wrist.up, (middle.position - wrist.position).normalized).normalized;
            Assert.Greater(Vector3.Dot(closed - open, palmSide), 0.01f, "the finger tip moves towards the palm");
            yield return null;
        }

        static Transform FindFinger(GrandmaHand hand, string suffix) => FindDeep(hand.transform, suffix);

        static Transform FindDeep(Transform root, string suffix)
        {
            if (root.name.EndsWith(suffix)) return root;
            foreach (Transform c in root)
            {
                var f = FindDeep(c, suffix);
                if (f != null) return f;
            }
            return null;
        }
    }
}
#endif
