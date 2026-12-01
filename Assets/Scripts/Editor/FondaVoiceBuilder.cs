using System.Collections.Generic;
using System.Linq;
using Fonda;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the grandma's voice (S7): fills the <see cref="GrandmaVoiceSet"/> asset with the clips in
/// Assets/Audio/Grandma (by file name) and adds the "Grandma Voice" object that listens to the game. The clips are the
/// source of truth: re-running the builder re-links them; the hint delay and volume already in the asset are kept.
/// Called from <see cref="FondaSceneBuilder.Build"/> after the gameplay content.
/// </summary>
public static class FondaVoiceBuilder
{
    const string ClipFolder = "Assets/Audio/Grandma";
    const string SetPath = "Assets/Data/GrandmaVoiceSet.asset";
    const string RecipeFolder = "Assets/Data/Recipes";

    // Dish file names, in the order of the clip suffixes: order_<suffix>.wav and habitual_<suffix>.wav.
    static readonly (string Suffix, string Recipe)[] Dishes =
    {
        ("hamburguesa_sola", "HamburguesaSola"),
        ("tazon_papas", "TazonDePapas"),
        ("hamburguesa_queso", "HamburguesaConQueso"),
        ("lomito_tomate", "LomitoConTomate"),
        ("hamburguesa_completa", "HamburguesaCompleta"),
        ("lomito_completo", "LomitoCompleto"),
    };

    public static void Build(Transform root, List<string> errors)
    {
        var clock = root.GetComponentInChildren<FondaClock>(true);
        var spawner = root.GetComponentInChildren<CustomerSpawner>(true);
        var shift = root.GetComponentInChildren<ShiftManager>(true);
        var jar = root.GetComponentInChildren<TipJar>(true);
        var seats = root.GetComponentsInChildren<BarSeat>(true).Where(s => s.Tray != null).ToArray();
        if (clock == null || spawner == null || shift == null || jar == null || seats.Length == 0)
        {
            Debug.LogError("[FondaVoiceBuilder] Clock, spawner, shift manager, tip jar or seats not found.");
            errors.Add("Grandma voice NOT built: clock, spawner, shift manager, tip jar or seats not found.");
            return;
        }

        var set = FillVoiceSet(errors);
        if (set == null) return;

        var go = new GameObject("Grandma Voice");
        go.transform.SetParent(root, false);
        // Her own voice: next to the player's head.
        go.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        var voice = go.AddComponent<GrandmaVoice>();
        var so = new SerializedObject(voice);
        so.FindProperty("voiceSet").objectReferenceValue = set;
        so.FindProperty("clock").objectReferenceValue = clock;
        so.FindProperty("spawner").objectReferenceValue = spawner;
        so.FindProperty("shift").objectReferenceValue = shift;
        so.FindProperty("tipJar").objectReferenceValue = jar;
        var seatsProp = so.FindProperty("seats");
        seatsProp.arraySize = seats.Length;
        for (int i = 0; i < seats.Length; i++) seatsProp.GetArrayElementAtIndex(i).objectReferenceValue = seats[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[FondaVoiceBuilder] Grandma Voice built with " + CountClips(set) + " clips.");
    }

    static GrandmaVoiceSet FillVoiceSet(List<string> errors)
    {
        var set = AssetDatabase.LoadAssetAtPath<GrandmaVoiceSet>(SetPath);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<GrandmaVoiceSet>();
            AssetDatabase.CreateAsset(set, SetPath);
        }
        var so = new SerializedObject(set);
        so.FindProperty("opening").objectReferenceValue = Clip("open_01", errors);
        FillDishes(so.FindProperty("orders"), "order_", errors);
        FillDishes(so.FindProperty("hints"), "habitual_", errors);
        FillClips(so.FindProperty("combos"), new[] { "combo_01", "combo_02", "combo_03" }, errors);
        FillClips(so.FindProperty("tips"), new[] { "tip_01", "tip_02" }, errors);
        FillClips(so.FindProperty("coinsThrown"), new[] { "coin_01", "coin_02" }, errors);
        so.FindProperty("sauceBadTip").objectReferenceValue = Clip("sauce_bad_tip", errors);
        so.FindProperty("sauceSlip").objectReferenceValue = Clip("sauce_slip", errors);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        return set;
    }

    static void FillDishes(SerializedProperty list, string prefix, List<string> errors)
    {
        list.arraySize = Dishes.Length;
        for (int i = 0; i < Dishes.Length; i++)
        {
            var entry = list.GetArrayElementAtIndex(i);
            var recipe = AssetDatabase.LoadAssetAtPath<RecipeData>(RecipeFolder + "/" + Dishes[i].Recipe + ".asset");
            if (recipe == null) errors.Add("Voice: recipe " + Dishes[i].Recipe + " not found.");
            entry.FindPropertyRelative("recipe").objectReferenceValue = recipe;
            entry.FindPropertyRelative("clip").objectReferenceValue = Clip(prefix + Dishes[i].Suffix, errors);
        }
    }

    static void FillClips(SerializedProperty list, string[] names, List<string> errors)
    {
        list.arraySize = names.Length;
        for (int i = 0; i < names.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Clip(names[i], errors);
    }

    static AudioClip Clip(string name, List<string> errors)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipFolder + "/" + name + ".wav");
        if (clip == null) errors.Add("Voice: clip " + name + ".wav not found in " + ClipFolder + ".");
        return clip;
    }

    static int CountClips(GrandmaVoiceSet set) =>
        (set.Opening != null ? 1 : 0) + set.Orders.Count(o => o.clip != null) + set.Hints.Count(o => o.clip != null) +
        set.Combos.Count(c => c != null) + set.Tips.Count(c => c != null) + set.CoinsThrown.Count(c => c != null) +
        (set.SauceBadTip != null ? 1 : 0) + (set.SauceSlip != null ? 1 : 0);
}
