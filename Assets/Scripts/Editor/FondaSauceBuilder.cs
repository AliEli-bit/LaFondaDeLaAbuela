using System.Collections.Generic;
using System.IO;
using Fonda;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Builds the two bottles of sauce (ketchup and mustard, KayKit models) at the left end of the bar, within reach
/// (GDD "Salsas"): grabbable, with the squirt, stain and sound of <see cref="SauceBottle"/>. They replace the
/// decorative bottles of the sketch.
/// </summary>
public static class FondaSauceBuilder
{
    const string ModelsFolder = "Assets/ThirdParty/KayKit_RestaurantBits";
    const string AtlasMaterialPath = "Assets/Art/Sketch/KayKit_Atlas.mat";
    const string PrefabFolder = "Assets/Prefabs/Sauces";
    const string ArtFolder = "Assets/Art/Sauces";
    const string StainTexturePath = ArtFolder + "/SauceStain.png";
    const float BottleHeight = 0.18f;

    // GDD "Distribución de la estación": left end of the bar, within reach of the hand.
    static readonly Vector2 KetchupSpot = new Vector2(-0.50f, 0.20f);
    static readonly Vector2 MustardSpot = new Vector2(-0.50f, 0.30f);

    struct Sauce
    {
        public string Model, Name;
        public Color Color;
        public Vector2 Spot;
    }

    static readonly Sauce[] Sauces =
    {
        new Sauce { Model = "ketchup", Name = "Ketchup", Color = new Color(0.78f, 0.09f, 0.07f), Spot = KetchupSpot },
        new Sauce { Model = "mustard", Name = "Mustard", Color = new Color(0.95f, 0.74f, 0.08f), Spot = MustardSpot },
    };

    public static void Build(Transform root, List<string> errors)
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(PrefabFolder);
        EnsureFolder("Assets/Art");
        EnsureFolder(ArtFolder);
        var texture = GetOrCreateStainTexture();
        var group = new GameObject("Sauces").transform;
        group.SetParent(root, false);

        foreach (var sauce in Sauces)
        {
            var prefab = BuildPrefab(sauce, texture, errors);
            if (prefab == null) continue;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            instance.transform.localPosition = new Vector3(sauce.Spot.x, FondaSceneBuilder.CounterHeight, sauce.Spot.y);
            instance.transform.localRotation = Quaternion.identity;
        }
    }

    static GameObject BuildPrefab(Sauce sauce, Texture2D texture, List<string> errors)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + sauce.Model + ".fbx");
        var atlas = AssetDatabase.LoadAssetAtPath<Material>(AtlasMaterialPath);
        if (source == null || atlas == null)
        {
            errors.Add("Sauce bottle NOT built: KayKit model or atlas missing for " + sauce.Model);
            Debug.LogError("[FondaSauceBuilder] KayKit model or atlas missing for " + sauce.Model);
            return null;
        }

        var go = new GameObject(sauce.Name);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
        model.name = "Model";
        model.transform.SetParent(go.transform, false);
        model.transform.rotation = source.transform.rotation; // keeps the FBX axis conversion
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = atlas;
            r.sharedMaterials = mats;
        }

        // Scale to the bottle height, then stand it on the origin, centered.
        var bounds = Measure(model);
        if (bounds.size.y <= 1e-5f)
        {
            errors.Add("Sauce bottle NOT built: " + sauce.Model + " has no size.");
            Object.DestroyImmediate(go);
            return null;
        }
        model.transform.localScale = source.transform.localScale * (BottleHeight / bounds.size.y);
        bounds = Measure(model);
        model.transform.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        bounds = Measure(model);

        float radius = Mathf.Max(0.02f, Mathf.Min(bounds.extents.x, bounds.extents.z));
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.radius = radius;
        capsule.height = bounds.size.y;
        capsule.center = new Vector3(0f, bounds.size.y / 2f, 0f);

        var body = go.AddComponent<Rigidbody>();
        body.mass = 0.3f;
        var grab = go.AddComponent<XRGrabInteractable>();

        // Held, the tip points where the hand points: the grip's forward is the bottle's up.
        var grip = new GameObject("Grip").transform;
        grip.SetParent(go.transform, false);
        grip.localPosition = new Vector3(0f, bounds.size.y * 0.35f, 0f);
        grip.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
        var nozzle = new GameObject("Nozzle").transform;
        nozzle.SetParent(go.transform, false);
        nozzle.localPosition = new Vector3(0f, bounds.size.y + 0.005f, 0f);

        var source3d = go.AddComponent<AudioSource>();
        source3d.playOnAwake = false;
        source3d.spatialBlend = 1f;
        source3d.minDistance = 0.3f;
        source3d.maxDistance = 6f;

        var bottle = go.AddComponent<SauceBottle>();
        var so = new SerializedObject(bottle);
        so.FindProperty("nozzle").objectReferenceValue = nozzle;
        so.FindProperty("stainMaterial").objectReferenceValue = GetOrCreateStainMaterial(sauce, texture);
        so.FindProperty("jetMaterial").objectReferenceValue = FondaSceneBuilder.GetOrCreateMaterial("SauceJet_" + sauce.Name, sauce.Color);
        so.FindProperty("audioSource").objectReferenceValue = source3d;
        so.ApplyModifiedPropertiesWithoutUndo();
        var grabSo = new SerializedObject(grab);
        grabSo.FindProperty("m_AttachTransform").objectReferenceValue = grip;
        grabSo.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + "/" + sauce.Name + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static Bounds Measure(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    // ---- Stain texture and materials -----------------------------------------------------------

    /// <summary>A white splat with a ragged edge and a few droplets, drawn once into a PNG (alpha is the shape).</summary>
    static Texture2D GetOrCreateStainTexture()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(StainTexturePath);
        if (existing != null) return existing;

        const int size = 128;
        var pixels = new Color32[size * size];
        var drops = new[] { new Vector3(0.30f, 0.12f, 0.060f), new Vector3(-0.28f, 0.22f, 0.045f), new Vector3(0.10f, -0.33f, 0.05f), new Vector3(-0.2f, -0.28f, 0.035f) };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float angle = Mathf.Atan2(v, u);
                // A wavy edge: a few sines of different frequency around the circle.
                float edge = 0.40f + 0.045f * Mathf.Sin(angle * 5f + 1f) + 0.03f * Mathf.Sin(angle * 9f + 2f) + 0.02f * Mathf.Sin(angle * 14f);
                bool inside = Mathf.Sqrt(u * u + v * v) < edge;
                foreach (var d in drops)
                    if ((new Vector2(u, v) - new Vector2(d.x, d.y)).magnitude < d.z) inside = true;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
            }
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        File.WriteAllBytes(StainTexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(StainTexturePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(StainTexturePath);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(StainTexturePath);
    }

    /// <summary>Unlit, alpha-clipped (opaque and cheap on the Quest): the sauce's colour with the splat as its shape.</summary>
    static Material GetOrCreateStainMaterial(Sauce sauce, Texture2D texture)
    {
        string path = "Assets/Materials/Blockout/SauceStain_" + sauce.Name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "SauceStain_" + sauce.Name };
        mat.SetColor("_BaseColor", sauce.Color);
        mat.SetTexture("_BaseMap", texture);
        mat.SetFloat("_AlphaClip", 1f);
        mat.SetFloat("_Cutoff", 0.5f);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
