using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Fonda;

/// <summary>
/// Creates the gameplay content for the Fonda scene: ingredient/recipe data assets for the menu in CLAUDE.md §5,
/// ingredient prefabs and dispensers in a row on the straight bar, three seats with one tray each, a customer prefab
/// and the customer spawner. Called from <see cref="FondaSceneBuilder.Build"/>. Assets are created or updated in place.
/// </summary>
public static class FondaCoreLoopBuilder
{
    // ---- Paths ----------------------------------------------------------------------------
    const string IngredientDataFolder = "Assets/Data/Ingredients";
    const string RecipeFolder = "Assets/Data/Recipes";
    const string PrefabFolder = "Assets/Prefabs/Ingredients";
    const string CustomerPrefabPath = "Assets/Prefabs/Customer.prefab";
    const string CoinPrefabPath = "Assets/Prefabs/TipCoin.prefab";
    const string CustomerProfileFolder = "Assets/Data/Customers";
    const string FeedbackSettingsPath = "Assets/Data/FeedbackSettings.asset";
    const string KenneyAudioFolder = "Assets/ThirdParty/Kenney_Audio";
    const string ModelsFolder = "Assets/ThirdParty/KayKit_RestaurantBits";
    const string AtlasMaterialPath = "Assets/Art/Sketch/KayKit_Atlas.mat"; // written by FondaSketchBuilder

    /// <summary>Default clips of each feedback cue, under Assets/ThirdParty/Kenney_Audio (feedback L2).</summary>
    public static readonly Dictionary<FeedbackCue, string[]> FeedbackClips = new Dictionary<FeedbackCue, string[]>
    {
        { FeedbackCue.Plop, KenneyClips("InterfaceSounds", "drop_001", "drop_002", "drop_003") },
        { FeedbackCue.Bell, KenneyClips("ImpactSounds", "impactBell_heavy_004") },
        { FeedbackCue.Wrong, KenneyClips("InterfaceSounds", "error_008") },
        { FeedbackCue.CoinsLeft, KenneyClips("RPGAudio", "handleCoins2") },
        { FeedbackCue.CoinBanked, KenneyClips("ImpactSounds", "impactGlass_light_000", "impactGlass_light_001",
            "impactGlass_light_002", "impactGlass_light_003", "impactGlass_light_004") },
    };

    static string[] KenneyClips(string pack, params string[] names) =>
        names.Select(n => KenneyAudioFolder + "/" + pack + "/" + n + ".ogg").ToArray();

    // ---- Layout (GDD §5 "Distribución de la estación"; meters, player at the origin facing +z,
    //      x to the right). Straight bar: dispensers in a row, one tray per seat. The side trays sit
    //      toward the centre (x = ±0.34) so their outer slot stays within reach. ------------------
    const float DispenserZ = 0.24f;
    const float TrayZ = 0.40f;
    const float SeatZ = 0.95f;
    static readonly Vector2 WaitingXZ = new Vector2(-0.35f, 1.65f); // peak hour: the customer waiting on foot
    // Seats in the order they are offered to customers: center, left, right (A4).
    static readonly float[] TrayX = { 0f, -0.34f, 0.34f };
    static readonly float[] SeatX = { 0f, -0.60f, 0.60f };
    static readonly string[] SeatNames = { "Center", "Left", "Right" };

    // The longest dish has 3 ingredients; 2 more layers leave room for wrong ones the player has not taken out yet.
    const int SlotCount = 5;
    const float MinDispenserToSlot = 0.15f;  // so a tray never grabs an ingredient resting on its dispenser
    const float BarEdgeMargin = 0.05f;       // keep things off the bar edges

    const float PlateHeight = 0.01f;
    const float SpawnLift = 0.045f;          // spawn point above the counter top
    const float TrayBaseHeight = 0.02f;
    const float TrayWidth = 0.20f;           // along x
    const float TrayBaseDepth = 0.16f;       // along z
    const float CatchHeight = 0.15f;         // the tray catches what is released this high above it
    const float BunDiameter = 0.11f;         // the bun the dish is piled on, and its lid
    const float BowlDiameter = 0.13f;
    const float BowlFill = 0.45f;            // how high inside the bowl the food rests (share of its height)
    const float MinIngredientHeight = 0.012f; // so a thin slice can still be grabbed

    // Tips (GDD §5 "Propinas en mano"; tips A2, A5).
    static readonly Vector2 TipJarXZ = new Vector2(0.53f, 0.24f); // right end of the bar
    const float JarInnerRadius = 0.06f;
    const float JarHeight = 0.14f;
    const float JarWall = 0.01f;
    const int JarWallSegments = 12;
    // On the customers' side of each tray; the side spots lean toward the centre to stay within reach.
    static readonly Vector2[] CoinSpots = { new Vector2(0f, 0.56f), new Vector2(-0.22f, 0.53f), new Vector2(0.22f, 0.53f) };
    const float MinTipToOthers = 0.10f;    // coin spots and jar vs dispensers, slots and each other
    const float CoinDiameter = 0.04f;
    const float CoinThickness = 0.008f;

    // ---- Shift (shift S1, S3) ---------------------------------------------------------------
    const string DifficultyPath = "Assets/Data/DifficultySettings.asset";
    const float WallClockX = 0.6f;          // right of the center seat, away from the door
    const float WallClockHeight = 2.20f;
    const float WallClockDiameter = 0.40f;
    const float WallClockDepth = 0.04f;
    static readonly Vector3 SummaryPosition = new Vector3(0f, 1.45f, 1.30f);


    class IngredientDef
    {
        public string Id, DisplayName;
        public string FileName => DisplayName.Replace("ó", "o");
        public float X;          // position along the dispenser row
        public string Model;     // KayKit Restaurant Bits model
        public float Footprint;  // longest side on the counter, in meters
    }

    // Left to right as in the GDD: lechuga, tomate, queso, medallón, lomito, papas, 0.16 m apart.
    static readonly IngredientDef[] Ingredients =
    {
        new IngredientDef { Id = "lechuga",  DisplayName = "Lechuga",  X = -0.40f, Model = "food_ingredient_lettuce_slice",  Footprint = 0.095f },
        new IngredientDef { Id = "tomate",   DisplayName = "Tomate",   X = -0.24f, Model = "food_ingredient_tomato_slice",   Footprint = 0.07f },
        new IngredientDef { Id = "queso",    DisplayName = "Queso",    X = -0.08f, Model = "food_ingredient_cheese_slice",   Footprint = 0.085f },
        new IngredientDef { Id = "medallon", DisplayName = "Medallón", X =  0.08f, Model = "food_ingredient_burger_cooked",  Footprint = 0.085f },
        new IngredientDef { Id = "lomito",   DisplayName = "Lomito",   X =  0.24f, Model = "food_ingredient_steak_pieces",   Footprint = 0.085f },
        new IngredientDef { Id = "papas",    DisplayName = "Papas",    X =  0.40f, Model = "food_ingredient_potato_chopped", Footprint = 0.075f },
    };

    class RecipeDef
    {
        public string FileName, DisplayName;
        public DishBase Base;
        public string[] IngredientIds;
    }

    // The menu confirmed by the author (CLAUDE.md §5, "Menú").
    static readonly RecipeDef[] Recipes =
    {
        new RecipeDef { FileName = "HamburguesaSola",     DisplayName = "Hamburguesa sola",      Base = DishBase.Bun,  IngredientIds = new[] { "medallon" } },
        new RecipeDef { FileName = "TazonDePapas",        DisplayName = "Tazón de papas",        Base = DishBase.Bowl, IngredientIds = new[] { "papas" } },
        new RecipeDef { FileName = "HamburguesaConQueso", DisplayName = "Hamburguesa con queso", Base = DishBase.Bun,  IngredientIds = new[] { "medallon", "queso" } },
        new RecipeDef { FileName = "LomitoConTomate",     DisplayName = "Lomito con tomate",     Base = DishBase.Bun,  IngredientIds = new[] { "lomito", "tomate" } },
        new RecipeDef { FileName = "HamburguesaCompleta", DisplayName = "Hamburguesa completa",  Base = DishBase.Bun,  IngredientIds = new[] { "medallon", "lechuga", "tomate" } },
        new RecipeDef { FileName = "LomitoCompleto",      DisplayName = "Lomito completo",       Base = DishBase.Bun,  IngredientIds = new[] { "lomito", "queso", "tomate" } },
    };

    // ---- Layout math (S1) -----------------------------------------------------------------

    static Vector3 OnFloor(float x, float z) => new Vector3(x, 0f, z);

    public static Vector3 DispenserPosition(string id)
    {
        foreach (var def in Ingredients)
            if (def.Id == id) return OnFloor(def.X, DispenserZ);
        throw new System.ArgumentException("Unknown ingredient " + id);
    }

    public static Vector3 TrayPosition(int seat) => OnFloor(TrayX[seat], TrayZ);
    public static Vector3 SeatPosition(int seat) => OnFloor(SeatX[seat], SeatZ);

    /// <summary>"Frasco de propinas en el extremo derecho de la barra".</summary>
    public static Vector3 TipJarPosition() => OnFloor(TipJarXZ.x, TipJarXZ.y);

    /// <summary>Center of the wall clock face (S1): on the back wall, 2.20 m high.</summary>
    public static Vector3 WallClockPosition() =>
        new Vector3(WallClockX, WallClockHeight, FondaSceneBuilder.BackWallZ - WallClockDepth / 2f);

    /// <summary>Where each seat's customer leaves coins: next to its tray without covering it (tips A2).</summary>
    public static Vector3 CoinSpotPosition(int seat) => OnFloor(CoinSpots[seat].x, CoinSpots[seat].y);

    // The slots of a tray all pile the dish on the middle of its base.
    static Vector3 SlotPosition(int seat) => TrayPosition(seat);

    /// <summary>True when the point is on the bar top, at least BarEdgeMargin from every edge.</summary>
    static bool OnBarTop(Vector3 p) =>
        Mathf.Abs(p.x) <= FondaSceneBuilder.BarHalfLength - BarEdgeMargin &&
        p.z >= FondaSceneBuilder.BarNearZ + BarEdgeMargin && p.z <= FondaSceneBuilder.BarFarZ - BarEdgeMargin;

    /// <summary>Returns every violated layout rule (empty when the layout is valid).</summary>
    public static List<string> ValidateLayout()
    {
        var problems = new List<string>();
        var dispensers = new List<(string name, Vector3 p)>();
        var slots = new List<(string name, Vector3 p)>();
        foreach (var def in Ingredients) dispensers.Add(("dispenser " + def.Id, DispenserPosition(def.Id)));
        for (int seat = 0; seat < SeatNames.Length; seat++)
            slots.Add(("seat " + SeatNames[seat] + " dish", SlotPosition(seat)));

        float maxReach = FondaSceneBuilder.MaxReach;
        foreach (var (name, p) in dispensers.Concat(slots))
        {
            var xz = new Vector2(p.x, p.z);
            float reach = xz.magnitude;
            if (reach >= maxReach)
                problems.Add(name + " is " + reach.ToString("F3") + " m from the player (limit " + maxReach + " m).");
            if (!OnBarTop(p))
                problems.Add(name + " at (" + p.x.ToString("F2") + ", " + p.z.ToString("F2") + ") is off the bar top.");
        }

        foreach (var (dName, d) in dispensers)
            foreach (var (sName, s) in slots)
            {
                float dist = Vector3.Distance(d, s);
                if (dist < MinDispenserToSlot)
                    problems.Add(dName + " is only " + dist.ToString("F3") + " m from " + sName + " (minimum " + MinDispenserToSlot + " m).");
            }

        // Tips: coin spots and the jar on the bar, within reach and clear of dispensers, slots and each other.
        var tipPoints = new List<(string name, Vector3 p)> { ("tip jar", TipJarPosition()) };
        for (int seat = 0; seat < SeatNames.Length; seat++) tipPoints.Add(("coin spot " + SeatNames[seat], CoinSpotPosition(seat)));
        foreach (var (name, p) in tipPoints)
        {
            float reach = new Vector2(p.x, p.z).magnitude;
            if (reach >= maxReach)
                problems.Add(name + " is " + reach.ToString("F3") + " m from the player (limit " + maxReach + " m).");
            if (!OnBarTop(p))
                problems.Add(name + " at (" + p.x.ToString("F2") + ", " + p.z.ToString("F2") + ") is off the bar top.");
            foreach (var (other, q) in dispensers.Concat(slots).Concat(tipPoints))
            {
                if (other == name) continue;
                float dist = Vector3.Distance(p, q);
                if (dist < MinTipToOthers)
                    problems.Add(name + " is only " + dist.ToString("F3") + " m from " + other + " (minimum " + MinTipToOthers + " m).");
            }
        }

        // Each tray catches over its whole surface: two trays must not overlap, or one drop could land in both.
        for (int a = 0; a < slots.Count; a++)
            for (int b = a + 1; b < slots.Count; b++)
            {
                var d = slots[a].p - slots[b].p;
                if (Mathf.Abs(d.x) < TrayWidth && Mathf.Abs(d.z) < TrayBaseDepth)
                    problems.Add(slots[a].name + " and " + slots[b].name + " overlap (" + Mathf.Abs(d.x).ToString("F3") + " m apart).");
            }
        return problems;
    }

    // ---- Build ----------------------------------------------------------------------------

    /// <summary>Creates data, prefabs and the scene objects under <paramref name="root"/>.</summary>
    public static void Build(Transform root, List<string> errors)
    {
        EnsureFolderPath(IngredientDataFolder);
        EnsureFolderPath(RecipeFolder);
        EnsureFolderPath(PrefabFolder);

        var data = new Dictionary<string, IngredientData>();
        var prefabs = new Dictionary<string, GameObject>();
        foreach (var def in Ingredients)
        {
            var asset = CreateOrUpdateIngredientData(def);
            var prefab = CreateOrUpdatePrefab(def, asset, errors);
            SetIngredientDataPrefab(asset, prefab);
            data[def.Id] = asset;
            prefabs[def.Id] = prefab;
        }

        var menu = new List<RecipeData>();
        foreach (var def in Recipes) menu.Add(CreateOrUpdateRecipe(def, data));

        var coinPrefab = BuildCoinPrefab();
        var seats = new BarSeat[SeatNames.Length];
        for (int i = 0; i < seats.Length; i++)
            seats[i] = BuildSeat(root, i, BuildTray(root, i, errors), coinPrefab);
        var tipJar = BuildTipJar(root);
        BuildDispensers(root, prefabs);
        var clock = BuildClock(root, errors);
        var profiles = GetOrCreateCustomerProfiles(menu, errors);
        var spawner = BuildSpawner(root, BuildCustomerPrefab(errors), seats, menu, profiles, clock, errors);
        var shift = BuildShiftManager(root, clock, spawner, tipJar);
        BuildFeedback(root, GetOrCreateFeedbackSettings(errors), seats, tipJar, shift);
        AssetDatabase.SaveAssets();
    }

    // ---- Data assets (S1) -----------------------------------------------------------------

    static IngredientData CreateOrUpdateIngredientData(IngredientDef def)
    {
        var path = IngredientDataFolder + "/" + def.FileName + ".asset";
        var asset = AssetDatabase.LoadAssetAtPath<IngredientData>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<IngredientData>();
            AssetDatabase.CreateAsset(asset, path);
        }
        var so = new SerializedObject(asset);
        so.FindProperty("id").stringValue = def.Id;
        so.FindProperty("displayName").stringValue = def.DisplayName;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        return asset;
    }

    static void SetIngredientDataPrefab(IngredientData asset, GameObject prefab)
    {
        var so = new SerializedObject(asset);
        so.FindProperty("prefab").objectReferenceValue = prefab;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
    }

    static RecipeData CreateOrUpdateRecipe(RecipeDef def, Dictionary<string, IngredientData> data)
    {
        var path = RecipeFolder + "/" + def.FileName + ".asset";
        var asset = AssetDatabase.LoadAssetAtPath<RecipeData>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<RecipeData>();
            AssetDatabase.CreateAsset(asset, path);
        }
        var so = new SerializedObject(asset);
        so.FindProperty("displayName").stringValue = def.DisplayName;
        so.FindProperty("dishBase").enumValueIndex = (int)def.Base;
        var list = so.FindProperty("ingredients");
        list.arraySize = def.IngredientIds.Length;
        for (int i = 0; i < def.IngredientIds.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = data[def.IngredientIds[i]];
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        return asset;
    }

    // ---- Ingredient prefabs (S2) ----------------------------------------------------------

    /// <summary>
    /// The KayKit model of the ingredient (GDD §5 "Menú") under a root that carries the physics: a box as big as the
    /// model, centered on the root, so it rests flat and its thickness on the pile is what is seen.
    /// </summary>
    static GameObject CreateOrUpdatePrefab(IngredientDef def, IngredientData data, List<string> errors)
    {
        var go = new GameObject(def.DisplayName);
        var size = AddModel(go.transform, def.Model, def.Footprint, errors);
        float height = Mathf.Max(size.y, MinIngredientHeight);
        // AddModel rests the model on the root; lower it so it rests on the bottom of the box instead.
        foreach (Transform model in go.transform) model.localPosition += Vector3.down * (height / 2f);
        go.AddComponent<BoxCollider>().size = new Vector3(size.x, height, size.z);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.2f;
        go.AddComponent<XRGrabInteractable>();
        var ingredient = go.AddComponent<Ingredient>();
        var so = new SerializedObject(ingredient);
        so.FindProperty("data").objectReferenceValue = data;
        so.ApplyModifiedPropertiesWithoutUndo();

        var path = PrefabFolder + "/" + def.FileName + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>
    /// Adds a KayKit model under <paramref name="parent"/>, scaled so its longest side on the counter measures
    /// <paramref name="footprint"/>, long side along x, centered on the parent and resting on its height.
    /// Returns the size it ends up with (zero when the model is missing).
    /// </summary>
    static Vector3 AddModel(Transform parent, string model, float footprint, List<string> errors)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + model + ".fbx");
        var atlas = AssetDatabase.LoadAssetAtPath<Material>(AtlasMaterialPath);
        if (source == null || atlas == null)
        {
            errors.Add("KayKit model or atlas material not found: " + model);
            Debug.LogError("[FondaCoreLoopBuilder] KayKit model or atlas material not found: " + model);
            return Vector3.zero;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
        go.transform.SetParent(parent, true);
        go.transform.position = parent.position;
        go.transform.rotation = source.transform.rotation; // keeps the axis conversion of the FBX
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = atlas;
            r.sharedMaterials = materials;
        }

        var bounds = Measure(go);
        if (bounds.size.z > bounds.size.x)
        {
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * source.transform.rotation;
            bounds = Measure(go);
        }
        float longest = Mathf.Max(bounds.size.x, bounds.size.z);
        if (longest <= 1e-5f) { errors.Add("Model has no size: " + model); return Vector3.zero; }
        go.transform.localScale = source.transform.localScale * (footprint / longest);

        bounds = Measure(go);
        var p = parent.position;
        go.transform.position += new Vector3(p.x - bounds.center.x, p.y - bounds.min.y, p.z - bounds.center.z);
        return bounds.size;
    }

    static Bounds Measure(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    // ---- Trays (S2; core-loop S4, S8, S9) -------------------------------------------------

    /// <summary>
    /// A small white puff that rises and fades when an ingredient lands. One burst, no looping, flat low-poly blobs
    /// (a sphere mesh instead of textured billboards) to match the art style.
    /// </summary>
    static ParticleSystem CreateSteam(Transform tray)
    {
        var go = new GameObject("Steam");
        go.transform.SetParent(tray, false);
        go.transform.localPosition = new Vector3(0f, TrayBaseHeight, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.03f);
        main.startColor = new Color(1f, 1f, 1f, 0.7f);
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 6, 8) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.035f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // cones point along +z by default; steam goes up

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.6f), new Keyframe(1f, 1.5f)));

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        renderer.sharedMaterial = GetOrCreateSteamMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    /// <summary>Unlit, transparent white for the steam puffs (URP particles shader).</summary>
    static Material GetOrCreateSteamMaterial()
    {
        const string path = "Assets/Materials/Blockout/Steam.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var mat = new Material(shader) { name = "Steam" };
        mat.SetFloat("_Surface", 1f); // transparent
        mat.SetFloat("_Blend", 0f); // alpha
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetColor("_BaseColor", Color.white);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static Tray BuildTray(Transform root, int seat, List<string> errors)
    {
        float top = FondaSceneBuilder.CounterHeight;
        var trayMat = FondaSceneBuilder.GetOrCreateMaterial("Tray", new Color(0.85f, 0.85f, 0.80f));

        var tray = new GameObject("Tray " + SeatNames[seat]);
        tray.transform.SetParent(root, false);
        tray.transform.localPosition = TrayPosition(seat) + Vector3.up * top;
        // Identity rotation: the tray faces the player.

        var baseGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseGo.name = "TrayBase";
        baseGo.transform.SetParent(tray.transform, false);
        baseGo.transform.localScale = new Vector3(TrayWidth, TrayBaseHeight, TrayBaseDepth);
        baseGo.transform.localPosition = new Vector3(0f, TrayBaseHeight / 2f, 0f);
        var baseRenderer = baseGo.GetComponent<Renderer>();
        baseRenderer.sharedMaterial = trayMat;

        // All slots sit on the middle of the dish and catch over the whole tray. The Tray opens only the next empty
        // one and moves its attach point to the top of the pile, so every drop lands on the stack.
        var slots = new XRSocketInteractor[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            var slotGo = new GameObject("Slot " + (i + 1));
            slotGo.transform.SetParent(tray.transform, false);
            slotGo.transform.localPosition = new Vector3(0f, TrayBaseHeight, 0f);

            var trigger = slotGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(TrayWidth, CatchHeight, TrayBaseDepth);
            trigger.center = new Vector3(0f, CatchHeight / 2f, 0f);

            var attach = new GameObject("Attach").transform;
            attach.SetParent(slotGo.transform, false);

            var socket = slotGo.AddComponent<XRSocketInteractor>();
            socket.attachTransform = attach;
            socket.showInteractableHoverMeshes = false;
            var filter = slotGo.AddComponent<IngredientOnlySocketFilter>(); // S9: sauces never enter a slot
            socket.startingHoverFilters.Add(filter);
            socket.startingSelectFilters.Add(filter);
            slots[i] = socket;
        }

        // The dish base sits under the slots, and the bun lid waits to close a correct dish. Visual only (no
        // collider), they are not ingredients.
        var bunBase = CreateDishVisual(tray.transform, "BunBase", "food_ingredient_bun_bottom", BunDiameter, 1f, errors);
        var bowlBase = CreateDishVisual(tray.transform, "BowlBase", "bowl", BowlDiameter, BowlFill, errors);
        var bunLid = CreateDishVisual(tray.transform, "BunLid", "food_ingredient_bun_top", BunDiameter, 1f, errors);

        var steam = CreateSteam(tray.transform);

        var trayComponent = tray.AddComponent<Tray>();
        var so = new SerializedObject(trayComponent);
        so.FindProperty("steam").objectReferenceValue = steam;
        so.FindProperty("order").objectReferenceValue = null; // closed until a customer sits down
        so.FindProperty("bunBase").objectReferenceValue = bunBase;
        so.FindProperty("bowlBase").objectReferenceValue = bowlBase;
        so.FindProperty("bunLid").objectReferenceValue = bunLid;
        so.FindProperty("flashRenderer").objectReferenceValue = baseRenderer;
        var slotsProp = so.FindProperty("slots");
        slotsProp.arraySize = slots.Length;
        for (int i = 0; i < slots.Length; i++)
            slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        return trayComponent;
    }

    /// <summary>A KayKit piece of the dish resting on the tray; its "Top" child marks where the pile starts.</summary>
    static GameObject CreateDishVisual(Transform tray, string name, string model, float diameter, float fill,
        List<string> errors)
    {
        var go = new GameObject(name);
        go.transform.SetParent(tray, false);
        go.transform.localPosition = new Vector3(0f, TrayBaseHeight, 0f);
        var size = AddModel(go.transform, model, diameter, errors);
        var top = new GameObject("Top").transform;
        top.SetParent(go.transform, false);
        top.localPosition = new Vector3(0f, size.y * fill, 0f);
        go.SetActive(false);
        return go;
    }

    // ---- Dispensers (core-loop S3) --------------------------------------------------------

    static void BuildDispensers(Transform root, Dictionary<string, GameObject> prefabs)
    {
        float top = FondaSceneBuilder.CounterHeight;
        var plateMat = FondaSceneBuilder.GetOrCreateMaterial("DispenserPlate", new Color(0.35f, 0.30f, 0.25f));

        foreach (var def in Ingredients)
        {
            var go = new GameObject("Dispenser_" + def.FileName);
            go.transform.SetParent(root, false);
            go.transform.localPosition = DispenserPosition(def.Id) + Vector3.up * top;

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.name = "Plate";
            plate.transform.SetParent(go.transform, false);
            plate.transform.localPosition = new Vector3(0f, PlateHeight / 2f, 0f);
            plate.transform.localScale = new Vector3(0.11f, PlateHeight / 2f, 0.11f); // cylinder height is 2 units
            plate.GetComponent<Renderer>().sharedMaterial = plateMat;
            Object.DestroyImmediate(plate.GetComponent<Collider>()); // visual only; the bar is the support

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetParent(go.transform, false);
            spawn.localPosition = new Vector3(0f, PlateHeight + SpawnLift, 0f);

            var dispenser = go.AddComponent<IngredientDispenser>();
            var so = new SerializedObject(dispenser);
            so.FindProperty("ingredientPrefab").objectReferenceValue = prefabs[def.Id];
            so.FindProperty("spawnPoint").objectReferenceValue = spawn;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ---- Seats (S2) -----------------------------------------------------------------------

    static BarSeat BuildSeat(Transform root, int seat, Tray tray, TipCoin coinPrefab)
    {
        var go = new GameObject("Seat " + SeatNames[seat]);
        go.transform.SetParent(root, false);
        go.transform.localPosition = SeatPosition(seat);
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // faces the player

        // KayKit stool from the sketch look (no collider: customers walk through it).
        FondaSketchBuilder.PlaceStool(go.transform, go.transform.position);

        var seatComponent = go.AddComponent<BarSeat>();
        var so = new SerializedObject(seatComponent);
        so.FindProperty("tray").objectReferenceValue = tray;
        so.FindProperty("seatPoint").objectReferenceValue = go.transform;

        var coinSpot = new GameObject("CoinSpot " + SeatNames[seat]).transform;
        coinSpot.SetParent(root, false);
        coinSpot.localPosition = CoinSpotPosition(seat) + Vector3.up * (FondaSceneBuilder.CounterHeight + 0.01f);
        // The coin row runs along the spot's local x, parallel to the bar edge.
        so.FindProperty("coinSpot").objectReferenceValue = coinSpot;
        so.FindProperty("coinPrefab").objectReferenceValue = coinPrefab;
        so.ApplyModifiedPropertiesWithoutUndo();
        return seatComponent;
    }

    // ---- Tips (tips S1-S3) -----------------------------------------------------------------

    /// <summary>Grabbable coin (A5: larger than a real one so it can be picked up in VR).</summary>
    static TipCoin BuildCoinPrefab()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "TipCoin";
        go.transform.localScale = new Vector3(CoinDiameter, CoinThickness / 2f, CoinDiameter);
        go.GetComponent<Renderer>().sharedMaterial = FondaSceneBuilder.GetOrCreateMaterial("Coin", new Color(0.95f, 0.75f, 0.20f));
        Object.DestroyImmediate(go.GetComponent<Collider>()); // a capsule would make the coin roll like a ball
        go.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.01f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; // small and thrown into the jar
        go.AddComponent<XRGrabInteractable>();
        go.AddComponent<TipCoin>();

        EnsureFolderPath("Assets/Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, CoinPrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<TipCoin>();
    }

    /// <summary>Open jar: a ring of wall boxes on a base, a trigger inside that counts coins, a pile and a label.</summary>
    static TipJar BuildTipJar(Transform root)
    {
        var glassMat = FondaSceneBuilder.GetOrCreateMaterial("TipJar", new Color(0.65f, 0.82f, 0.90f));
        var coinMat = FondaSceneBuilder.GetOrCreateMaterial("Coin", new Color(0.95f, 0.75f, 0.20f));

        var jar = new GameObject("TipJar");
        jar.transform.SetParent(root, false);
        jar.transform.localPosition = TipJarPosition() + Vector3.up * FondaSceneBuilder.CounterHeight;

        var bottom = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bottom.name = "Bottom";
        bottom.transform.SetParent(jar.transform, false);
        float outer = (JarInnerRadius + JarWall) * 2f;
        bottom.transform.localScale = new Vector3(outer, JarWall / 2f, outer);
        bottom.transform.localPosition = new Vector3(0f, JarWall / 2f, 0f);
        bottom.GetComponent<Renderer>().sharedMaterial = glassMat;
        Object.DestroyImmediate(bottom.GetComponent<Collider>());
        bottom.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);

        float segment = 2f * Mathf.PI * (JarInnerRadius + JarWall / 2f) / JarWallSegments * 1.05f;
        for (int i = 0; i < JarWallSegments; i++)
        {
            float a = i * 360f / JarWallSegments;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall " + i;
            wall.transform.SetParent(jar.transform, false);
            wall.transform.localRotation = Quaternion.Euler(0f, a, 0f);
            wall.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, JarHeight / 2f, JarInnerRadius + JarWall / 2f);
            wall.transform.localScale = new Vector3(segment, JarHeight, JarWall);
            wall.GetComponent<Renderer>().sharedMaterial = glassMat;
        }

        // Trigger filling the inside of the jar: a released coin in here is counted.
        var trigger = jar.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        float inside = JarInnerRadius * 1.4f;
        trigger.size = new Vector3(inside, JarHeight - JarWall, inside);
        trigger.center = new Vector3(0f, JarWall + (JarHeight - JarWall) / 2f, 0f);

        var pile = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pile.name = "Pile";
        pile.transform.SetParent(jar.transform, false);
        pile.transform.localScale = new Vector3(JarInnerRadius * 1.8f, 0.001f, JarInnerRadius * 1.8f);
        pile.transform.localPosition = new Vector3(0f, JarWall, 0f);
        pile.GetComponent<Renderer>().sharedMaterial = coinMat;
        Object.DestroyImmediate(pile.GetComponent<Collider>());
        pile.SetActive(false);

        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(jar.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, JarHeight + 0.06f, 0f); // forward is away from the player
        var label = labelGo.AddComponent<TextMeshPro>();
        label.rectTransform.sizeDelta = new Vector2(0.3f, 0.06f);
        label.fontSize = 0.5f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.20f, 0.15f, 0.10f);
        label.text = "Propinas: $0";

        var tipJar = jar.AddComponent<TipJar>();
        var so = new SerializedObject(tipJar);
        so.FindProperty("label").objectReferenceValue = label;
        so.FindProperty("pile").objectReferenceValue = pile.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
        return tipJar;
    }

    // ---- Customers (S3-S5) ----------------------------------------------------------------

    const string CharacterFolder = "Assets/Art/Characters/";
    // The chibi heads are about twice a real head; at full Blender size a seated customer fills the player's view.
    const float CustomerLookScale = 0.75f;
    static readonly string[] CustomerTypes = { "Office", "Grandpa", "Child", "Regular", "Worker", "Student", "Tourist", "Stingy" };
    public static IReadOnlyList<string> CustomerTypeNames => CustomerTypes;

    /// <summary>Starting values of one customer type (customer types S2, A1-A6).</summary>
    public struct CustomerProfileDef
    {
        public string Type, DisplayName, OrderTitle;
        public float Patience, Eat;
        public int MinCoins, MaxCoins;
        /// <summary>Recipe file names; null: any dish.</summary>
        public string[] Favorites;
        /// <summary>How it takes a squirt of sauce, and what it says (GDD "Salsas", "Tipos de cliente").</summary>
        public SauceReaction Sauce;
        public string SauceLine;
        /// <summary>How it takes an ingredient thrown at it (the same effects as sauce), and what it says.</summary>
        public SauceReaction Food;
        public string FoodLine;
    }

    // The GDD table (S2) with the tip ranges of A1, the tourist's longer meal (A2) and "lo de siempre" (A6).
    public static readonly CustomerProfileDef[] CustomerProfiles =
    {
        new CustomerProfileDef { Type = "Office",  DisplayName = "Oficinista apurado", Patience = 0.7f, Eat = 1f, MinCoins = 0, MaxCoins = 3,
            Sauce = SauceReaction.Annoyed, SauceLine = "¡Y yo con prisa!",
            Food = SauceReaction.Annoyed, FoodLine = "¡Mi camisa! ¡Y tengo reunión!" },
        new CustomerProfileDef { Type = "Grandpa", DisplayName = "Abuelito paciente",  Patience = 1.5f, Eat = 1f, MinCoins = 1, MaxCoins = 3, Favorites = new[] { "HamburguesaSola", "TazonDePapas" },
            Sauce = SauceReaction.Indifferent, SauceLine = "¡Igualita que antes, doña!",
            Food = SauceReaction.Indifferent, FoodLine = "¡Como en mis tiempos, doña!" },
        new CustomerProfileDef { Type = "Child",   DisplayName = "Niño",               Patience = 1.0f, Eat = 1f, MinCoins = 1, MaxCoins = 2, Favorites = new[] { "TazonDePapas" },
            Sauce = SauceReaction.Likes, SauceLine = "¡Jajajaja!",
            Food = SauceReaction.Likes, FoodLine = "¡Guerra de comida! ¡Jajaja!" },
        new CustomerProfileDef { Type = "Regular", DisplayName = "Habitual",           Patience = 1.0f, Eat = 1f, MinCoins = 2, MaxCoins = 3, OrderTitle = "¡Lo de siempre, doña!",
            Sauce = SauceReaction.Indifferent, SauceLine = "¡Qué ofensa!… ja, ja",
            Food = SauceReaction.Indifferent, FoodLine = "¿Esa es la entrada, doña?… ja, ja" },
        new CustomerProfileDef { Type = "Worker",  DisplayName = "Trabajador de obra", Patience = 1.0f, Eat = 1f, MinCoins = 2, MaxCoins = 3, Favorites = new[] { "HamburguesaCompleta", "LomitoCompleto" },
            Sauce = SauceReaction.Annoyed, SauceLine = "Con la manga y listo.",
            Food = SauceReaction.Annoyed, FoodLine = "¡Ey, que esto no es la obra!" },
        new CustomerProfileDef { Type = "Student", DisplayName = "Estudiante",         Patience = 1.2f, Eat = 1f, MinCoins = 1, MaxCoins = 2, Favorites = new[] { "HamburguesaSola", "TazonDePapas" },
            Sauce = SauceReaction.Indifferent, SauceLine = "¡Esto va para la foto!",
            Food = SauceReaction.Indifferent, FoodLine = "¿Es una degustación gratis?" },
        new CustomerProfileDef { Type = "Tourist", DisplayName = "Turista",            Patience = 1.3f, Eat = 2f, MinCoins = 0, MaxCoins = 3,
            Sauce = SauceReaction.Likes, SauceLine = "¡Bravo! ¡Qué show!",
            Food = SauceReaction.Likes, FoodLine = "¡Wow! ¡Comida voladora!" },
        new CustomerProfileDef { Type = "Stingy",  DisplayName = "Tacaño",             Patience = 1.0f, Eat = 1f, MinCoins = 0, MaxCoins = 1,
            Sauce = SauceReaction.VeryAnnoyed, SauceLine = "¡Qué falta de respeto!",
            Food = SauceReaction.VeryAnnoyed, FoodLine = "¡Esto no lo pienso pagar!" },
    };

    /// <summary>
    /// One profile asset per customer type (A8): created with the GDD values only when missing, so hand-tuned values
    /// survive a rebuild.
    /// </summary>
    static CustomerProfile[] GetOrCreateCustomerProfiles(List<RecipeData> menu, List<string> errors)
    {
        EnsureFolderPath(CustomerProfileFolder);
        var profiles = new CustomerProfile[CustomerProfiles.Length];
        for (int i = 0; i < CustomerProfiles.Length; i++)
        {
            var def = CustomerProfiles[i];
            var path = CustomerProfileFolder + "/" + def.Type + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<CustomerProfile>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CustomerProfile>();
                var so = new SerializedObject(asset);
                so.FindProperty("displayName").stringValue = def.DisplayName;
                so.FindProperty("lookIndex").intValue = System.Array.IndexOf(CustomerTypes, def.Type);
                so.FindProperty("patienceMultiplier").floatValue = def.Patience;
                so.FindProperty("eatMultiplier").floatValue = def.Eat;
                so.FindProperty("minCoins").intValue = def.MinCoins;
                so.FindProperty("maxCoins").intValue = def.MaxCoins;
                so.FindProperty("orderTitle").stringValue = def.OrderTitle;
                so.FindProperty("weight").floatValue = 1f;
                var favorites = so.FindProperty("favorites");
                var names = def.Favorites ?? new string[0];
                favorites.arraySize = names.Length;
                for (int f = 0; f < names.Length; f++)
                {
                    int r = System.Array.FindIndex(Recipes, x => x.FileName == names[f]);
                    if (r < 0 || r >= menu.Count) errors.Add(def.Type + " favourite " + names[f] + " is not on the menu.");
                    favorites.GetArrayElementAtIndex(f).objectReferenceValue = r >= 0 && r < menu.Count ? menu[r] : null;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(asset, path);
            }
            // The sauce reaction is new: fill it in on profiles made before it, but never over a hand-tuned line.
            var sauceSo = new SerializedObject(asset);
            if (string.IsNullOrEmpty(sauceSo.FindProperty("sauceLine").stringValue))
            {
                sauceSo.FindProperty("sauceReaction").enumValueIndex = (int)def.Sauce;
                sauceSo.FindProperty("sauceLine").stringValue = def.SauceLine;
                sauceSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
            // So is the food reaction: same rule, never over a hand-tuned line.
            var foodSo = new SerializedObject(asset);
            if (string.IsNullOrEmpty(foodSo.FindProperty("foodLine").stringValue))
            {
                foodSo.FindProperty("foodReaction").enumValueIndex = (int)def.Food;
                foodSo.FindProperty("foodLine").stringValue = def.FoodLine;
                foodSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
            if (asset.LookIndex < 0 || asset.LookIndex >= CustomerTypes.Length)
                errors.Add(path + " has look index " + asset.LookIndex + "; it shows a random character.");
            profiles[i] = asset;
        }
        return profiles;
    }

    /// <summary>
    /// Customer prefab: the 8 Blender characters under one body (one shown at random per customer) and a speech bubble.
    /// Falls back to the blockout primitives when the characters are missing. No colliders.
    /// </summary>
    static Customer BuildCustomerPrefab(List<string> errors)
    {
        var skinMat = FondaSceneBuilder.GetOrCreateMaterial("CustomerSkin", new Color(0.87f, 0.68f, 0.52f));
        var bodyMat = FondaSceneBuilder.GetOrCreateMaterial("CustomerBody", new Color(0.25f, 0.45f, 0.80f));
        var faceMat = FondaSceneBuilder.GetOrCreateMaterial("CustomerMood", new Color(0.30f, 0.80f, 0.35f));
        var bubbleMat = FondaSceneBuilder.GetOrCreateMaterial("SpeechBubble", Color.white);

        var root = new GameObject("Customer");
        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);

        var looks = BuildLooks(body, errors);
        if (looks.Count > 0) return SaveCustomerPrefab(root, body, null, null, null, looks, BuildBubble(body, bubbleMat));

        var torso = Part(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.75f, 0f), new Vector3(0.36f, 0.55f, 0.30f), bodyMat);
        var head = Part(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 1.45f, 0f), Vector3.one * 0.24f, skinMat);
        // A nose so the facing direction and the head shake read from the bar.
        Part(PrimitiveType.Sphere, "Nose", head.transform, new Vector3(0f, 0f, 0.5f), Vector3.one * 0.25f, skinMat);
        var mood = Part(PrimitiveType.Sphere, "Mood", body, new Vector3(0f, 1.66f, 0f), Vector3.one * 0.08f, faceMat);
        return SaveCustomerPrefab(root, body, head.transform, torso.GetComponent<Renderer>(), mood.GetComponent<Renderer>(),
            looks, BuildBubble(body, bubbleMat));
    }

    static TextMeshPro BuildBubble(Transform body, Material bubbleMat)
    {
        var bubbleGo = new GameObject("Bubble");
        bubbleGo.transform.SetParent(body, false);
        bubbleGo.transform.localPosition = new Vector3(0f, 1.88f, 0f);
        var text = bubbleGo.AddComponent<TextMeshPro>();
        text.rectTransform.sizeDelta = new Vector2(0.6f, 0.2f);
        text.fontSize = 0.7f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.15f, 0.12f, 0.10f);
        text.text = "Pedido";
        var back = Part(PrimitiveType.Quad, "Background", bubbleGo.transform, new Vector3(0f, 0f, 0.005f), new Vector3(0.64f, 0.22f, 1f), bubbleMat);
        back.transform.localRotation = Quaternion.identity;
        // Where the ordered ingredients appear as small models, under the dish name (the text sits on top then).
        var icons = new GameObject("Icons");
        icons.transform.SetParent(bubbleGo.transform, false);
        icons.transform.localPosition = new Vector3(0f, -0.055f, -0.02f);
        icons.SetActive(false);
        return text;
    }

    /// <summary>One inactive instance of each Blender character under the body, with the parts Customer drives.</summary>
    static List<CustomerLook> BuildLooks(Transform body, List<string> errors)
    {
        var looks = new List<CustomerLook>();
        foreach (var type in CustomerTypes)
        {
            var path = CharacterFolder + "Customer_" + type + ".fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
            {
                errors.Add("Missing character " + path + "; customers use the blockout figure.");
                return new List<CustomerLook>();
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, body);
            go.name = "Customer_" + type;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * CustomerLookScale;

            var parts = go.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name, t => t);
            Transform Find(string name)
            {
                if (parts.TryGetValue(name, out var t)) return t;
                errors.Add(path + " has no " + name + ".");
                return null;
            }
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(r.bounds);

            looks.Add(new CustomerLook
            {
                Root = go, Hips = Find("Hips"), Head = Find("Head"), LegL = Find("Leg_L"), LegR = Find("Leg_R"),
                Happy = Find("Face_Happy")?.gameObject, Neutral = Find("Face_Neutral")?.gameObject,
                Angry = Find("Face_Angry")?.gameObject,
                Height = bounds.max.y - go.transform.position.y,
            });
            go.SetActive(false);
        }
        return looks;
    }

    static Customer SaveCustomerPrefab(GameObject root, Transform body, Transform head, Renderer bodyRenderer,
        Renderer faceRenderer, List<CustomerLook> looks, TextMeshPro bubble)
    {
        // Thrown things bump into the customer: a collider on the body (it follows the sitting pose) and a kinematic
        // rigidbody, because the customer is moved by code and a hit must never push it.
        var rigidbody = root.AddComponent<Rigidbody>();
        rigidbody.isKinematic = true;
        rigidbody.useGravity = false;
        var hitBox = body.gameObject.AddComponent<CapsuleCollider>();
        hitBox.direction = 1;
        hitBox.height = 1.4f;
        hitBox.radius = 0.22f;
        hitBox.center = new Vector3(0f, 0.7f, 0f);

        var customer = root.AddComponent<Customer>();
        var so = new SerializedObject(customer);
        so.FindProperty("hitBox").objectReferenceValue = hitBox;
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("head").objectReferenceValue = head;
        so.FindProperty("bodyRenderer").objectReferenceValue = bodyRenderer;
        so.FindProperty("faceRenderer").objectReferenceValue = faceRenderer;
        so.FindProperty("bubble").objectReferenceValue = bubble;
        so.FindProperty("iconRow").objectReferenceValue = bubble.transform.Find("Icons");
        so.FindProperty("seatHeight").floatValue = FondaSketchBuilder.StoolHeight;
        var list = so.FindProperty("looks");
        list.arraySize = looks.Count;
        for (int i = 0; i < looks.Count; i++)
        {
            var e = list.GetArrayElementAtIndex(i);
            var l = looks[i];
            e.FindPropertyRelative("Root").objectReferenceValue = l.Root;
            e.FindPropertyRelative("Hips").objectReferenceValue = l.Hips;
            e.FindPropertyRelative("Head").objectReferenceValue = l.Head;
            e.FindPropertyRelative("LegL").objectReferenceValue = l.LegL;
            e.FindPropertyRelative("LegR").objectReferenceValue = l.LegR;
            e.FindPropertyRelative("Happy").objectReferenceValue = l.Happy;
            e.FindPropertyRelative("Neutral").objectReferenceValue = l.Neutral;
            e.FindPropertyRelative("Angry").objectReferenceValue = l.Angry;
            e.FindPropertyRelative("Height").floatValue = l.Height;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        EnsureFolderPath("Assets/Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, CustomerPrefabPath);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<Customer>();
    }

    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static CustomerSpawner BuildSpawner(Transform root, Customer prefab, BarSeat[] seats, List<RecipeData> menu,
        CustomerProfile[] profiles, FondaClock clock, List<string> errors)
    {
        var door = new GameObject("Door").transform;
        door.SetParent(root, false);
        door.localPosition = new Vector3(FondaSceneBuilder.DoorCenterX, 0f, FondaSceneBuilder.BackWallZ - 0.2f);
        door.localRotation = Quaternion.Euler(0f, 180f, 0f);

        // Peak hour: with every seat taken, one more customer waits on foot here, facing the bar.
        var waitingSpot = new GameObject("Waiting Spot").transform;
        waitingSpot.SetParent(root, false);
        waitingSpot.localPosition = new Vector3(WaitingXZ.x, 0f, WaitingXZ.y);
        waitingSpot.rotation = seats[0].SeatPoint.rotation;

        var go = new GameObject("CustomerSpawner");
        go.transform.SetParent(root, false);
        var spawner = go.AddComponent<CustomerSpawner>();
        var so = new SerializedObject(spawner);
        so.FindProperty("waitingSpot").objectReferenceValue = waitingSpot;
        so.FindProperty("customerPrefab").objectReferenceValue = prefab;
        so.FindProperty("door").objectReferenceValue = door;
        so.FindProperty("clock").objectReferenceValue = clock;
        var seatsProp = so.FindProperty("seats");
        seatsProp.arraySize = seats.Length;
        for (int i = 0; i < seats.Length; i++) seatsProp.GetArrayElementAtIndex(i).objectReferenceValue = seats[i];
        var menuProp = so.FindProperty("menu");
        menuProp.arraySize = menu.Count;
        for (int i = 0; i < menu.Count; i++) menuProp.GetArrayElementAtIndex(i).objectReferenceValue = menu[i];
        var profilesProp = so.FindProperty("profiles");
        profilesProp.arraySize = profiles.Length;
        for (int i = 0; i < profiles.Length; i++) profilesProp.GetArrayElementAtIndex(i).objectReferenceValue = profiles[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        if (prefab == null) errors.Add("Customer prefab could not be saved at " + CustomerPrefabPath + ".");
        if (menu.Count != Recipes.Length) errors.Add("Menu has " + menu.Count + " recipes, expected " + Recipes.Length + ".");
        return spawner;
    }

    // ---- Shift: clock, wall clock and summary (shift S1, S3, S5) ------------------------------

    /// <summary>Balance asset (A7): created with the GDD defaults only when missing, so hand-tuned values survive.</summary>
    static DifficultySettings GetOrCreateDifficulty()
    {
        var asset = AssetDatabase.LoadAssetAtPath<DifficultySettings>(DifficultyPath);
        if (asset != null) return asset;
        EnsureFolderPath("Assets/Data");
        asset = ScriptableObject.CreateInstance<DifficultySettings>();
        AssetDatabase.CreateAsset(asset, DifficultyPath);
        return asset;
    }

    /// <summary>Round wall clock on the back wall with hour and minute hands, driven by <see cref="FondaClock"/>.</summary>
    static FondaClock BuildClock(Transform root, List<string> errors)
    {
        var settings = GetOrCreateDifficulty();
        if (settings == null) errors.Add("DifficultySettings could not be saved at " + DifficultyPath + ".");

        var faceMat = FondaSceneBuilder.GetOrCreateMaterial("ClockFace", new Color(0.97f, 0.95f, 0.88f));
        var handMat = FondaSceneBuilder.GetOrCreateMaterial("ClockHand", new Color(0.15f, 0.12f, 0.10f));

        var go = new GameObject("WallClock");
        go.transform.SetParent(root, false);
        go.transform.localPosition = WallClockPosition();

        // Cylinder lying with its axis along z: a disc facing the player.
        var face = Part(PrimitiveType.Cylinder, "Face", go.transform, Vector3.zero,
            new Vector3(WallClockDiameter, WallClockDepth / 2f, WallClockDiameter), faceMat);
        face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        float front = -WallClockDepth / 2f - 0.005f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f;
            var tick = Part(PrimitiveType.Cube, "Tick " + i, go.transform, Vector3.zero,
                new Vector3(0.012f, i % 3 == 0 ? 0.04f : 0.02f, 0.005f), handMat);
            tick.transform.localRotation = Quaternion.Euler(0f, 0f, -a);
            tick.transform.localPosition = tick.transform.localRotation * new Vector3(0f, WallClockDiameter * 0.42f, 0f) +
                                           new Vector3(0f, 0f, front);
        }

        var hourHand = Hand(go.transform, "HourHand", 0.10f, 0.016f, front - 0.004f, handMat);
        var minuteHand = Hand(go.transform, "MinuteHand", 0.16f, 0.010f, front - 0.010f, handMat);

        var clock = go.AddComponent<FondaClock>();
        var so = new SerializedObject(clock);
        so.FindProperty("settings").objectReferenceValue = settings;
        so.FindProperty("hourHand").objectReferenceValue = hourHand;
        so.FindProperty("minuteHand").objectReferenceValue = minuteHand;
        so.ApplyModifiedPropertiesWithoutUndo();
        return clock;
    }

    /// <summary>A pivot at the clock center with a bar pointing to 12 o'clock (local +y).</summary>
    static Transform Hand(Transform clock, string name, float length, float width, float z, Material mat)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(clock, false);
        pivot.localPosition = new Vector3(0f, 0f, z);
        Part(PrimitiveType.Cube, "Bar", pivot, new Vector3(0f, length / 2f, 0f), new Vector3(width, length, 0.004f), mat);
        return pivot;
    }

    static ShiftManager BuildShiftManager(Transform root, FondaClock clock, CustomerSpawner spawner, TipJar tipJar)
    {
        var labelGo = new GameObject("ShiftSummary");
        labelGo.transform.SetParent(root, false);
        labelGo.transform.localPosition = SummaryPosition; // forward is +z: readable from the player
        var label = labelGo.AddComponent<TextMeshPro>();
        label.rectTransform.sizeDelta = new Vector2(1.2f, 0.6f);
        label.fontSize = 1.2f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.20f, 0.15f, 0.10f);
        label.text = "¡Se terminó el turno!";

        var go = new GameObject("ShiftManager");
        go.transform.SetParent(root, false);
        var manager = go.AddComponent<ShiftManager>();
        var so = new SerializedObject(manager);
        so.FindProperty("clock").objectReferenceValue = clock;
        so.FindProperty("spawner").objectReferenceValue = spawner;
        so.FindProperty("tipJar").objectReferenceValue = tipJar;
        so.FindProperty("summaryLabel").objectReferenceValue = label;
        so.ApplyModifiedPropertiesWithoutUndo();
        labelGo.SetActive(false);
        return manager;
    }

    // ---- Feedback (sounds S1, S3-S6) ----------------------------------------------------------

    /// <summary>The feedback settings asset with the Kenney clips; created only if missing so tuning is kept (A6).</summary>
    static FeedbackSettings GetOrCreateFeedbackSettings(List<string> errors)
    {
        var settings = AssetDatabase.LoadAssetAtPath<FeedbackSettings>(FeedbackSettingsPath);
        if (settings != null) return settings;

        EnsureFolderPath(System.IO.Path.GetDirectoryName(FeedbackSettingsPath).Replace('\\', '/'));
        settings = ScriptableObject.CreateInstance<FeedbackSettings>();
        var so = new SerializedObject(settings);
        foreach (var pair in FeedbackClips)
        {
            var clips = so.FindProperty(FeedbackField(pair.Key)).FindPropertyRelative("clips");
            clips.arraySize = pair.Value.Length;
            for (int i = 0; i < pair.Value.Length; i++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(pair.Value[i]);
                if (clip == null) errors.Add("Feedback clip not found: " + pair.Value[i]);
                clips.GetArrayElementAtIndex(i).objectReferenceValue = clip;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(settings, FeedbackSettingsPath);
        return settings;
    }

    static string FeedbackField(FeedbackCue cue)
    {
        switch (cue)
        {
            case FeedbackCue.Plop: return "plop";
            case FeedbackCue.Bell: return "bell";
            case FeedbackCue.Wrong: return "wrong";
            case FeedbackCue.CoinsLeft: return "coinsLeft";
            default: return "coinBanked";
        }
    }

    static void BuildFeedback(Transform root, FeedbackSettings settings, BarSeat[] seats, TipJar tipJar, ShiftManager shift)
    {
        var go = new GameObject("Feedback");
        go.transform.SetParent(root, false);
        var manager = go.AddComponent<FeedbackManager>();
        var so = new SerializedObject(manager);
        so.FindProperty("settings").objectReferenceValue = settings;
        var trays = so.FindProperty("trays");
        var seatsProp = so.FindProperty("seats");
        trays.arraySize = seats.Length;
        seatsProp.arraySize = seats.Length;
        for (int i = 0; i < seats.Length; i++)
        {
            trays.GetArrayElementAtIndex(i).objectReferenceValue = seats[i] != null ? seats[i].Tray : null;
            seatsProp.GetArrayElementAtIndex(i).objectReferenceValue = seats[i];
        }
        so.FindProperty("tipJar").objectReferenceValue = tipJar;
        so.FindProperty("shiftManager").objectReferenceValue = shift;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---- Helpers --------------------------------------------------------------------------

    static void EnsureFolderPath(string path)
    {
        var parts = path.Split('/');
        var current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            var next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
