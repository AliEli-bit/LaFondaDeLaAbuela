#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Fonda.Tests
{
    /// <summary>The shift waits on the main menu until the player starts it.</summary>
    public class MainMenuTests
    {
        const string ScenePath = "Assets/Scenes/Fonda.unity";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = true; // OpenXR logs errors without a headset
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheShift_WaitsForTheMenu_AndStartsOnce()
        {
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var clock = Object.FindAnyObjectByType<FondaClock>();
            var spawner = Object.FindAnyObjectByType<CustomerSpawner>();
            Assert.IsNotNull(menu, "the scene has a main menu (rebuild it if it does not)");

            yield return new WaitForSeconds(3f); // longer than the first arrival
            Assert.IsFalse(clock.enabled);
            Assert.IsFalse(spawner.enabled);
            Assert.AreEqual(0f, clock.Elapsed);
            Assert.AreEqual(0, spawner.Active.Count);

            menu.StartShift();
            menu.StartShift();
            yield return new WaitForSeconds(3f);
            Assert.IsTrue(menu.ShiftStarted);
            Assert.Greater(clock.Elapsed, 0f);
            Assert.AreEqual(1, spawner.Active.Count, "the first customer comes in after the start");
        }

        [UnityTest]
        public IEnumerator Replay_ShowsWhenTheShiftCloses_AndAsksToReload()
        {
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var replay = menu.transform.Find("Replay").gameObject;
            int reloads = 0;
            menu.ReloadScene = () => reloads++;
            Assert.IsFalse(replay.activeSelf);

            menu.StartShift();
            Object.FindAnyObjectByType<ShiftManager>().onShiftClosed.Invoke();
            yield return null;
            Assert.IsTrue(replay.activeSelf, "the button shows with the summary");

            replay.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.AreEqual(1, reloads);
        }
    }
}
#endif
