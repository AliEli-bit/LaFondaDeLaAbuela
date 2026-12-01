using System.Collections.Generic;
using System.IO;
using Fonda;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Development tool: renders the grandma's hand to PNG files in Temp/HandPreview (open, fist and squeezing with the
/// index, seen from the thumb side and from the palm side) so its pose can be checked with good light, without a headset.
/// Tools/Fonda/Hand Preview (PNG). In edit mode the skin only follows the bones on the next editor update, so each
/// capture waits a few updates after the pose is set.
/// </summary>
public static class FondaHandPreview
{
    struct Shot { public string name; public float grip, trigger; public Vector3 dir, up; }

    static readonly Queue<Shot> shots = new Queue<Shot>();
    static GrandmaHand hand;
    static GameObject camObject, lightObject;
    static Camera cam;
    static RenderTexture rt;
    static string dir;
    static Shot current;
    static bool posed;
    static int wait;

    [MenuItem("Tools/Fonda/Hand Preview (PNG)")]
    public static void Run()
    {
        var hands = Object.FindObjectsByType<GrandmaHand>(FindObjectsSortMode.None);
        if (hands.Length == 0) { Debug.LogError("[FondaHandPreview] No GrandmaHand in the open scene."); return; }
        hand = hands[0];
        dir = Path.Combine("Temp", "HandPreview");
        Directory.CreateDirectory(dir);

        camObject = new GameObject("Hand Preview Camera");
        cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.6f, 0.68f);
        cam.orthographic = true;
        cam.orthographicSize = 0.13f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 0.9f;
        rt = new RenderTexture(640, 640, 24);
        cam.targetTexture = rt;
        lightObject = new GameObject("Hand Preview Light");
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;

        var t = hand.transform;
        var poses = new (string name, float grip, float trigger)[] { ("open", 0f, 0f), ("fist", 1f, 0f), ("index", 1f, 1f) };
        // The profile (looking down the thumb axis, fingers up) shows the curl; the side views show the skin and the dress.
        var views = new (string name, Vector3 dir, Vector3 up)[]
        {
            ("profile", -t.up, t.forward),
            ("side+x", -t.right, t.up),
            ("side-x", t.right, t.up),
        };
        shots.Clear();
        foreach (var pose in poses)
            foreach (var view in views)
                shots.Enqueue(new Shot { name = pose.name + "_" + view.name, grip = pose.grip, trigger = pose.trigger, dir = view.dir, up = view.up });
        posed = false;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (hand == null) { Finish(); return; }
        if (wait > 0) { wait--; EditorApplication.QueuePlayerLoopUpdate(); return; }
        if (!posed)
        {
            if (shots.Count == 0) { Finish(); return; }
            current = shots.Dequeue();
            if (current.name.StartsWith("open")) hand.SetAllCurl(0f); else hand.SetImmediate(current.grip, current.trigger);
            Vector3 center = hand.transform.position + hand.transform.forward * 0.02f;
            camObject.transform.position = center - current.dir * 0.5f;
            camObject.transform.rotation = Quaternion.LookRotation(current.dir, current.up);
            lightObject.transform.rotation = Quaternion.LookRotation(current.dir + Vector3.down * 0.4f + current.up * 0.2f);
            posed = true;
            wait = 4; // let the editor update the skin
            EditorApplication.QueuePlayerLoopUpdate();
            return;
        }
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(dir, current.name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        posed = false;
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        if (hand != null) hand.SetAllCurl(0f);
        if (cam != null) cam.targetTexture = null;
        if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
        if (camObject != null) Object.DestroyImmediate(camObject);
        if (lightObject != null) Object.DestroyImmediate(lightObject);
        Debug.Log("[FondaHandPreview] Rendered to " + Path.GetFullPath(dir));
    }
}
