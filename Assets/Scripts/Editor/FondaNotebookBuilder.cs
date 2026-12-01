using System.Collections.Generic;
using System.Linq;
using Fonda;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the recipe notebook at the left end of the bar (GDD §5) and the tutorial that drives it: a leaning page
/// facing the player, with a step page (dish drawn, grandma's line) and a menu page (six dishes). Read only: no
/// colliders. Called from <see cref="FondaSceneBuilder.Build"/> after the gameplay content.
/// </summary>
public static class FondaNotebookBuilder
{
    // Center of the page: over the recipe-book spot of the bar (CLAUDE.md §5: x = -0.86, near the left end).
    // 0.46 wide, 0.46 tall, leaning back 30° so it faces the player's eyes.
    const float PageWidth = 0.46f;
    const float PageHeight = 0.46f;
    const float LeanDegrees = 30f;
    static readonly Vector2 PageSpot = new Vector2(-0.86f, 0.50f);
    // Where the player's eyes are, to point the page at them.
    static readonly Vector3 EyePosition = new Vector3(0f, 1.36f, 0f);

    static readonly Color Paper = new Color(0.97f, 0.92f, 0.80f);
    static readonly Color Cover = new Color(0.45f, 0.27f, 0.14f);
    static readonly Color Ink = new Color(0.20f, 0.13f, 0.08f);

    public static void Build(Transform root, List<string> errors)
    {
        var clock = root.GetComponentInChildren<FondaClock>(true);
        var spawner = root.GetComponentInChildren<CustomerSpawner>(true);
        var jar = root.GetComponentInChildren<TipJar>(true);
        var seats = root.GetComponentsInChildren<BarSeat>(true).Where(s => s.Tray != null).ToArray();
        if (clock == null || spawner == null || jar == null || seats.Length == 0)
        {
            Debug.LogError("[FondaNotebookBuilder] Clock, spawner, tip jar or seats not found.");
            errors.Add("Notebook NOT built: clock, spawner, tip jar or seats not found.");
            return;
        }

        var notebook = new GameObject("Recipe Notebook");
        notebook.transform.SetParent(root, false);
        float lean = LeanDegrees * Mathf.Deg2Rad;
        notebook.transform.localPosition = new Vector3(PageSpot.x, FondaSceneBuilder.CounterHeight + 0.02f + PageHeight / 2f * Mathf.Cos(lean), PageSpot.y);
        // +z points away from the reader (everything in the Fonda is seen from -z); leaning back tilts the top away.
        var toEye = EyePosition - notebook.transform.localPosition;
        float yaw = Mathf.Atan2(-toEye.x, -toEye.z) * Mathf.Rad2Deg;
        notebook.transform.localRotation = Quaternion.Euler(LeanDegrees, yaw, 0f);
        var book = notebook.AddComponent<RecipeBook>();

        var coverMat = FondaSceneBuilder.GetOrCreateMaterial("NotebookCover", Cover);
        var paperMat = FondaSceneBuilder.GetOrCreateMaterial("NotebookPaper", Paper);
        Quad(notebook.transform, "Cover", new Vector3(0f, 0f, 0.004f), new Vector2(PageWidth + 0.03f, PageHeight + 0.03f), coverMat);
        Quad(notebook.transform, "Paper", Vector3.zero, new Vector2(PageWidth, PageHeight), paperMat);

        // Step page.
        var step = new GameObject("StepPage").transform;
        step.SetParent(notebook.transform, false);
        var heading = Text(step, "Heading", new Vector3(0f, 0.17f, -0.005f), new Vector2(0.42f, 0.08f), 0.55f, TextAlignmentOptions.Center);
        heading.textWrappingMode = TextWrappingModes.NoWrap;
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 0.3f;
        heading.fontSizeMax = 0.55f;
        heading.fontStyle = FontStyles.Bold;
        var stepIcons = new GameObject("Icons").transform;
        stepIcons.SetParent(step, false);
        stepIcons.localPosition = new Vector3(0f, 0.06f, -0.02f);
        var line = Text(step, "Line", new Vector3(0f, -0.08f, -0.005f), new Vector2(0.42f, 0.2f), 0.32f, TextAlignmentOptions.Top);

        // Menu page: two columns of three dishes, the name over its ingredients.
        var menu = new GameObject("MenuPage").transform;
        menu.SetParent(notebook.transform, false);
        var header = Text(menu, "Header", new Vector3(0f, 0.195f, -0.005f), new Vector2(0.42f, 0.07f), 0.55f, TextAlignmentOptions.Center);
        header.fontStyle = FontStyles.Bold;
        header.text = "Menú";
        var bookSo = new SerializedObject(book);
        var cells = bookSo.FindProperty("cells");
        const int rows = 3;
        cells.arraySize = rows * 2;
        for (int i = 0; i < rows * 2; i++)
        {
            float x = i % 2 == 0 ? -0.115f : 0.115f;
            float y = 0.10f - (i / 2) * 0.13f;
            var name = Text(menu, "Name " + (i + 1), new Vector3(x, y + 0.035f, -0.005f), new Vector2(0.21f, 0.07f), 0.3f, TextAlignmentOptions.Center);
            name.enableAutoSizing = true;
            name.fontSizeMin = 0.2f;
            name.fontSizeMax = 0.3f;
            var icons = new GameObject("Icons " + (i + 1)).transform;
            icons.SetParent(menu, false);
            icons.localPosition = new Vector3(x, y - 0.03f, -0.02f);
            var cell = cells.GetArrayElementAtIndex(i);
            cell.FindPropertyRelative("Name").objectReferenceValue = name;
            cell.FindPropertyRelative("Icons").objectReferenceValue = icons;
        }
        bookSo.FindProperty("stepPage").objectReferenceValue = step.gameObject;
        bookSo.FindProperty("heading").objectReferenceValue = heading;
        bookSo.FindProperty("line").objectReferenceValue = line;
        bookSo.FindProperty("stepIcons").objectReferenceValue = stepIcons;
        bookSo.FindProperty("menuPage").objectReferenceValue = menu.gameObject;
        bookSo.ApplyModifiedPropertiesWithoutUndo();
        menu.gameObject.SetActive(false);

        // The tutorial listens to the seats, their trays and the jar.
        var tutorialGo = new GameObject("GrandmaTutorial");
        tutorialGo.transform.SetParent(root, false);
        var tutorial = tutorialGo.AddComponent<GrandmaTutorial>();
        var so = new SerializedObject(tutorial);
        so.FindProperty("clock").objectReferenceValue = clock;
        so.FindProperty("spawner").objectReferenceValue = spawner;
        so.FindProperty("tipJar").objectReferenceValue = jar;
        so.FindProperty("book").objectReferenceValue = book;
        var seatsProp = so.FindProperty("seats");
        var traysProp = so.FindProperty("trays");
        seatsProp.arraySize = seats.Length;
        traysProp.arraySize = seats.Length;
        for (int i = 0; i < seats.Length; i++)
        {
            seatsProp.GetArrayElementAtIndex(i).objectReferenceValue = seats[i];
            traysProp.GetArrayElementAtIndex(i).objectReferenceValue = seats[i].Tray;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Quad(Transform parent, string name, Vector3 position, Vector2 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        Object.DestroyImmediate(go.GetComponent<Collider>()); // only read, never touched
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    static TextMeshPro Text(Transform parent, string name, Vector3 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var text = go.AddComponent<TextMeshPro>();
        text.rectTransform.sizeDelta = size;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Ink;
        text.text = "";
        return text;
    }
}
