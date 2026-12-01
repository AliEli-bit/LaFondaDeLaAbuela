using System.Collections.Generic;
using System.Linq;
using Fonda;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Builds the grandma's hands (S7, GDD §5): replaces the controller models with the XR Hands model (from the XR Hands
/// sample) in a flat skin colour, dressed with an apron sleeve and a bracelet, and wires its fingers to the grip and
/// trigger. The model's bones can point any way, so the builder works out how to turn it to hold a controller (fingers
/// forward, thumb up) and which way each finger bends towards the palm. Called from <see cref="FondaSceneBuilder.Build"/>.
/// </summary>
public static class FondaHandsBuilder
{
    const string ModelFolder = "Assets/Samples/XR Hands/1.8.1/HandVisualizer/Models";
    const string MeshFolder = "Assets/Art/Hands";

    static readonly Color Skin = new Color(0.87f, 0.66f, 0.52f);
    static readonly Color Sleeve = new Color(0.78f, 0.25f, 0.22f);
    static readonly Color Cuff = new Color(0.97f, 0.94f, 0.86f);
    static readonly Color Bracelet = new Color(0.93f, 0.74f, 0.28f);

    // Degrees each joint bends at full curl (knuckle to tip).
    static readonly float[] FingerAngles = { 65f, 80f, 50f };
    static readonly float[] ThumbAngles = { 15f, 25f, 30f };

    public static void Build(GameObject rig, List<string> errors)
    {
        foreach (var side in new[] { "Left", "Right" })
        {
            var controller = FindDeep(rig.transform, side + " Controller");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + side + "Hand.fbx");
            if (controller == null || model == null)
            {
                Debug.LogError("[FondaHandsBuilder] " + side + " controller or hand model not found.");
                errors.Add("Grandma hand (" + side + ") NOT built: controller or " + ModelFolder + "/" + side + "Hand.fbx not found.");
                continue;
            }
            BuildHand(controller, model, side, errors);
        }
        AssetDatabase.SaveAssets();
    }

    static void BuildHand(Transform controller, GameObject model, string side, List<string> errors)
    {
        // The controller's own model goes: she has hands.
        var visual = controller.Find(side + " Controller Visual");
        if (visual != null) visual.gameObject.SetActive(false);

        var pivot = new GameObject("Grandma Hand").transform;
        pivot.SetParent(controller, false);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, pivot);
        string p = side == "Left" ? "L_" : "R_";
        Transform Bone(string name) => FindDeep(instance.transform, p + name);

        var wrist = Bone("Wrist");
        var indexBase = Bone("IndexMetacarpal");
        var middleBase = Bone("MiddleMetacarpal");
        var ringBase = Bone("RingMetacarpal");
        var littleBase = Bone("LittleMetacarpal");
        var thumbBase = Bone("ThumbMetacarpal");
        if (new[] { wrist, indexBase, middleBase, ringBase, littleBase, thumbBase }.Any(b => b == null))
        {
            Debug.LogError("[FondaHandsBuilder] " + side + " hand model has no expected bones.");
            errors.Add("Grandma hand (" + side + ") NOT built: bones of the model not found.");
            Object.DestroyImmediate(pivot.gameObject);
            return;
        }

        // Turn the model so the fingers point forward (+z) and the thumb up (+y), as a hand holding a controller.
        Vector3 fingers = (middleBase.position - wrist.position).normalized;
        Vector3 thumbSide = Vector3.ProjectOnPlane(thumbBase.position - littleBase.position, fingers).normalized;
        Quaternion turn = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(fingers, thumbSide));
        instance.transform.localRotation = turn * instance.transform.localRotation;
        // Palm centre on the controller's grip point.
        Vector3 palm = (indexBase.position + middleBase.position + ringBase.position + littleBase.position) / 4f;
        instance.transform.localPosition -= pivot.InverseTransformPoint(palm);

        var skin = FondaSceneBuilder.GetOrCreateMaterial("GrandmaSkin", Skin);
        foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = skin;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        float width = Vector3.Distance(indexBase.position, littleBase.position);
        DressWrist(pivot, wrist.position, width, side);

        var hand = pivot.gameObject.AddComponent<GrandmaHand>();
        var so = new SerializedObject(hand);
        so.FindProperty("interactor").objectReferenceValue = controller.GetComponentInChildren<NearFarInteractor>(true);
        var list = new List<(FingerKind, string[], string, float[])>
        {
            (FingerKind.Thumb, new[] { "ThumbMetacarpal", "ThumbProximal", "ThumbDistal" }, "ThumbTip", ThumbAngles),
            (FingerKind.Index, new[] { "IndexProximal", "IndexIntermediate", "IndexDistal" }, "IndexTip", FingerAngles),
            (FingerKind.Middle, new[] { "MiddleProximal", "MiddleIntermediate", "MiddleDistal" }, "MiddleTip", FingerAngles),
            (FingerKind.Ring, new[] { "RingProximal", "RingIntermediate", "RingDistal" }, "RingTip", FingerAngles),
            (FingerKind.Little, new[] { "LittleProximal", "LittleIntermediate", "LittleDistal" }, "LittleTip", FingerAngles),
        };
        var fingersProp = so.FindProperty("fingers");
        fingersProp.arraySize = list.Count;
        // The back of the hand is the wrist's up; the fingers close towards the other side.
        Vector3 dorsal = Vector3.ProjectOnPlane(wrist.up, fingers).normalized;
        for (int f = 0; f < list.Count; f++)
        {
            var (kind, names, tipName, angles) = list[f];
            var joints = names.Select(Bone).ToArray();
            var tip = Bone(tipName);
            if (joints.Any(j => j == null) || tip == null)
            {
                errors.Add("Grandma hand (" + side + "): finger " + kind + " not found in the model.");
                continue;
            }
            // Closing direction: towards the palm; the thumb crosses towards the base of the ring finger.
            Vector3 want = kind == FingerKind.Thumb ? (ringBase.position - tip.position).normalized : -dorsal;
            Vector3 axis = BestAxis(joints, tip, angles, want);
            var entry = fingersProp.GetArrayElementAtIndex(f);
            entry.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            SetObjects(entry.FindPropertyRelative("joints"), joints);
            var rest = entry.FindPropertyRelative("rest");
            rest.arraySize = joints.Length;
            for (int j = 0; j < joints.Length; j++) rest.GetArrayElementAtIndex(j).quaternionValue = joints[j].localRotation;
            var max = entry.FindPropertyRelative("maxAngles");
            max.arraySize = angles.Length;
            for (int j = 0; j < angles.Length; j++) max.GetArrayElementAtIndex(j).floatValue = angles[j];
            entry.FindPropertyRelative("axis").vector3Value = axis;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[FondaHandsBuilder] " + side + " grandma hand built (width " + width.ToString("0.000") + " m).");
    }

    /// <summary>
    /// The bone-space axis (one of ±x, ±y, ±z) that, bending the whole finger with its angles, moves the tip most
    /// towards <paramref name="want"/>. The pose of the bones is restored afterwards.
    /// </summary>
    static Vector3 BestAxis(Transform[] joints, Transform tip, float[] angles, Vector3 want)
    {
        var rest = joints.Select(j => j.localRotation).ToArray();
        Vector3 before = tip.position;
        Vector3 best = Vector3.right;
        float bestScore = float.NegativeInfinity;
        foreach (var axis in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
        {
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = rest[i] * Quaternion.AngleAxis(angles[i], axis);
            float score = Vector3.Dot(tip.position - before, want);
            if (score > bestScore) { bestScore = score; best = axis; }
        }
        for (int i = 0; i < joints.Length; i++) joints[i].localRotation = rest[i];
        return best;
    }

    // ---- The sleeve and the bracelet: low-poly rings around the wrist, built as meshes saved to Assets/Art/Hands.

    static void DressWrist(Transform pivot, Vector3 wristWorld, float width, string side)
    {
        EnsureMeshFolder();
        Vector3 wrist = pivot.InverseTransformPoint(wristWorld);
        float radius = width * 0.62f;
        // Behind the wrist (-z): the bracelet at the wrist, then the white cuff and the red sleeve.
        var bracelet = MakeRing(side + "Bracelet", wrist + Vector3.back * 0.006f, radius * 0.92f, 0.0065f, Bracelet, "GrandmaBracelet", pivot);
        var cuff = MakeTube(side + "Cuff", wrist + Vector3.back * 0.02f, radius, 0.03f, Cuff, "GrandmaCuff", pivot);
        var sleeve = MakeTube(side + "Sleeve", wrist + Vector3.back * 0.05f, radius * 1.08f, 0.13f, Sleeve, "GrandmaSleeve", pivot);
    }

    static GameObject MakeTube(string name, Vector3 start, float radius, float length, Color color, string material, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = start;
        var mesh = new Mesh { name = name };
        const int seg = 12;
        var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            v.Add(dir * radius); n.Add(dir);                                  // front ring
            v.Add(dir * radius + Vector3.back * length); n.Add(dir);          // back ring
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2, b = ((i + 1) % seg) * 2;
            t.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
        }
        // Inner face too, so the tube is solid from inside the sleeve as well.
        int inner = v.Count;
        for (int i = 0; i < seg * 2; i++) { v.Add(v[i]); n.Add(-n[i]); }
        for (int i = 0; i < seg; i++)
        {
            int a = inner + i * 2, b = inner + ((i + 1) % seg) * 2;
            t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
        }
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        Finish(go, mesh, color, material, name);
        return go;
    }

    static GameObject MakeRing(string name, Vector3 center, float major, float minor, Color color, string material, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        var mesh = new Mesh { name = name };
        const int ringSeg = 14, tubeSeg = 6;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < ringSeg; i++)
        {
            float a = i / (float)ringSeg * Mathf.PI * 2f;
            var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int j = 0; j < tubeSeg; j++)
            {
                float b = j / (float)tubeSeg * Mathf.PI * 2f;
                var normal = radial * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                v.Add(radial * major + normal * minor); n.Add(normal);
            }
        }
        for (int i = 0; i < ringSeg; i++)
            for (int j = 0; j < tubeSeg; j++)
            {
                int a = i * tubeSeg + j, b = ((i + 1) % ringSeg) * tubeSeg + j;
                int a2 = i * tubeSeg + (j + 1) % tubeSeg, b2 = ((i + 1) % ringSeg) * tubeSeg + (j + 1) % tubeSeg;
                t.AddRange(new[] { a, b, a2, b, b2, a2 });
            }
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        Finish(go, mesh, color, material, name);
        return go;
    }

    static void Finish(GameObject go, Mesh mesh, Color color, string material, string name)
    {
        string path = MeshFolder + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(path); // rebuilt from scratch each time
        AssetDatabase.CreateAsset(mesh, path);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = FondaSceneBuilder.GetOrCreateMaterial(material, color);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static void EnsureMeshFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Art", "Hands");
    }

    static void SetObjects(SerializedProperty array, Object[] objects)
    {
        array.arraySize = objects.Length;
        for (int i = 0; i < objects.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform child in root)
        {
            var found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
