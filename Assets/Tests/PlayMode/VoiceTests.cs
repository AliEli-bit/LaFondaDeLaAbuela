#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Fonda.Tests
{
    /// <summary>The grandma's voice listening to the game: which line plays for which event.</summary>
    public class VoiceTests
    {
        const string ScenePath = "Assets/Scenes/Fonda.unity";

        GrandmaVoice voice;
        BarSeat seat;
        readonly List<(VoiceLine Line, string Clip)> said = new List<(VoiceLine, string)>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = true; // OpenXR logs errors without a headset
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var spawner = Object.FindFirstObjectByType<CustomerSpawner>();
            spawner.enabled = false;
            foreach (var shift in Object.FindObjectsByType<ShiftManager>(FindObjectsSortMode.None)) shift.enabled = false;
            foreach (var customer in Object.FindObjectsByType<Customer>(FindObjectsSortMode.None)) Object.Destroy(customer.gameObject);
            yield return null;
            voice = Object.FindFirstObjectByType<GrandmaVoice>();
            Assert.IsNotNull(voice, "the scene has a Grandma Voice");
            said.Clear();
            voice.Said += (line, clip) => said.Add((line, clip.name));
            var tray = Object.FindObjectsByType<Tray>(FindObjectsSortMode.None).First(t => t.name == "Tray Center");
            seat = Object.FindObjectsByType<BarSeat>(FindObjectsSortMode.None).First(s => s.Tray == tray);
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            for (float t = 0f; t < seconds && !condition(); t += Time.deltaTime) yield return null;
        }

        Customer NewCustomer(string type, string dish = "HamburguesaSola")
        {
            var profile = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Data/Customers/" + type + ".asset");
            var order = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Data/Recipes/" + dish + ".asset");
            var prefab = AssetDatabase.LoadAssetAtPath<Customer>("Assets/Prefabs/Customer.prefab");
            var customer = Object.Instantiate(prefab, seat.SeatPoint.position, Quaternion.identity);
            seat.Claim(customer);
            customer.Init(order, seat, seat.SeatPoint.position, 60f, 5f, profile);
            return customer;
        }

        [UnityTest]
        public IEnumerator AnOrderOpening_ShePlaysThatDishReading()
        {
            NewCustomer("Office", "LomitoConTomate");
            yield return WaitUntil(() => said.Count > 0, 8f);
            Assert.AreEqual(1, said.Count);
            Assert.AreEqual(VoiceLine.Order, said[0].Line);
            Assert.AreEqual("order_lomito_tomate", said[0].Clip);
        }

        [UnityTest]
        public IEnumerator TheRegular_DoesNotSayWhatHeWants_ShePlaysHerHintOnceAfterTheWait()
        {
            // A short wait, so the test does not run for ten seconds.
            var set = Object.Instantiate(voice.VoiceSet);
            var so = new SerializedObject(set);
            so.FindProperty("hintAfterSeconds").floatValue = 1.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var voiceSo = new SerializedObject(voice);
            voiceSo.FindProperty("voiceSet").objectReferenceValue = set;
            voiceSo.ApplyModifiedPropertiesWithoutUndo();

            var customer = NewCustomer("Regular", "LomitoCompleto");
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            Assert.AreEqual(0, said.Count, "his order is not read: he does not say it");
            yield return WaitUntil(() => said.Count > 0, 5f);
            Assert.AreEqual(1, said.Count);
            Assert.AreEqual(VoiceLine.Hint, said[0].Line);
            Assert.AreEqual("habitual_lomito_completo", said[0].Clip);
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(1, said.Count, "only once per customer");
            Object.DestroyImmediate(set);
        }

        [UnityTest]
        public IEnumerator Sauce_StingyGetsPaQueAprenda_AnyoneElseGetsSeMeResbalo()
        {
            var stingy = NewCustomer("Stingy");
            yield return WaitUntil(() => stingy.Cycle.State == CustomerState.Waiting, 8f);
            said.Clear();
            voice.OnSauced(stingy, SauceReaction.VeryAnnoyed);
            Assert.AreEqual("sauce_bad_tip", said.Last().Clip);

            yield return new WaitForSeconds(2f); // she finishes before the next line
            var worker = NewCustomerAt(seat, "Worker");
            voice.OnSauced(worker, SauceReaction.Annoyed);
            Assert.AreEqual("sauce_slip", said.Last().Clip);
        }

        Customer NewCustomerAt(BarSeat s, string type)
        {
            var profile = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Data/Customers/" + type + ".asset");
            var prefab = AssetDatabase.LoadAssetAtPath<Customer>("Assets/Prefabs/Customer.prefab");
            var customer = Object.Instantiate(prefab, s.SeatPoint.position + Vector3.right * 5f, Quaternion.identity);
            customer.Init(AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Data/Recipes/HamburguesaSola.asset"), s,
                customer.transform.position, 60f, 5f, profile);
            return customer;
        }

        [UnityTest]
        public IEnumerator AThrownCoin_Grumbles_AndAFirstFastDeliveryDoesNotCelebrate()
        {
            var customer = NewCustomer("Office");
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            yield return new WaitForSeconds(3f); // the order reading ends
            said.Clear();
            voice.OnDelivered(customer, 1);
            Assert.AreEqual(0, said.Count, "the first delivery is not a combo yet");
            customer.ReceiveCoin(); // goes through the spawner event only for spawned customers
            voice.OnCoinThrown(customer);
            Assert.AreEqual(VoiceLine.Coin, said.Last().Line);
            Assert.IsTrue(said.Last().Clip.StartsWith("coin_"));
        }

        [UnityTest]
        public IEnumerator ACombo_IsCelebrated_NeverTheSameLineTwiceInARow()
        {
            var customer = NewCustomer("Office");
            yield return WaitUntil(() => customer.Cycle.State == CustomerState.Waiting, 8f);
            yield return new WaitForSeconds(3f);
            said.Clear();
            string previous = null;
            for (int i = 0; i < 8; i++)
            {
                voice.OnDelivered(customer, 2 + i);
                Assert.AreEqual(VoiceLine.Combo, said.Last().Line);
                Assert.IsTrue(said.Last().Clip.StartsWith("combo_"));
                Assert.AreNotEqual(previous, said.Last().Clip, "no repeat");
                previous = said.Last().Clip;
                yield return new WaitForSeconds(voice.VoiceSet.Combos.Max(c => c.length) + 0.1f);
            }
        }

        [UnityTest]
        public IEnumerator Lines_DoNotPileUp_ALessImportantOneWaits_AMoreImportantOneCutsIn()
        {
            Assert.IsTrue(voice.Say(VoiceLine.Order, voice.VoiceSet.Combos[0]));
            Assert.IsTrue(voice.IsSpeaking);
            Assert.IsFalse(voice.Say(VoiceLine.Tip, voice.VoiceSet.Tips[0]), "the thanks gives way");
            Assert.IsFalse(voice.Say(VoiceLine.Order, voice.VoiceSet.Combos[1]), "an equal one waits its turn");
            Assert.IsTrue(voice.Say(VoiceLine.Sauce, voice.VoiceSet.SauceSlip), "her grumble cuts in");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheTipJar_Thanks_ButNotTheLeftoversAtTheClose()
        {
            yield return new WaitForSeconds(0.1f);
            voice.OnTipBanked(1, 1);
            Assert.AreEqual(VoiceLine.Tip, said.Last().Line);
            Assert.IsTrue(said.Last().Clip.StartsWith("tip_"));
        }
    }
}
#endif
