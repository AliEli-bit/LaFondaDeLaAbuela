using System.Collections.Generic;
using Fonda;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Builds the main menu of the Fonda scene: a chalkboard behind the bar, pressed by pointing and pulling the trigger
/// (world-space UI), plus the "Volver a jugar" button of the end of the shift. Called from <see cref="FondaSceneBuilder.Build"/> after the gameplay content.
/// </summary>
public static class FondaMenuBuilder
{
    // Board in front of the player, at eye height, 1 m away. 1 UI unit = 1 mm.
    static readonly Vector3 BoardPosition = new Vector3(0f, 1.38f, 1.00f);
    static readonly Vector2 BoardSize = new Vector2(900f, 600f);
    const float UnitScale = 0.001f;
    const float FrameWidth = 30f;

    // "Volver a jugar": under the end-of-shift summary, low enough not to cover it.
    static readonly Vector3 ReplayPosition = new Vector3(0f, 1.02f, 1.05f);
    static readonly Vector2 ReplaySize = new Vector2(480f, 140f);

    static readonly Color Wood = new Color(0.45f, 0.27f, 0.14f);
    static readonly Color Slate = new Color(0.13f, 0.24f, 0.19f);
    static readonly Color Chalk = new Color(0.96f, 0.95f, 0.88f);
    static readonly Color ButtonColor = new Color(0.93f, 0.76f, 0.46f);
    static readonly Color Ink = new Color(0.20f, 0.13f, 0.08f);

    const string HowToText =
        "<b>1. Armá el pedido:</b> agarrá cada ingrediente (botón lateral) y soltalo en la bandeja.\n\n" +
        "<b>2. Entregá:</b> cuando la bandeja coincide, el cliente toma su plato.\n\n" +
        "<b>3. Cobrá:</b> agarrá las monedas y echalas al frasco.";

    public static void Build(Transform root, List<string> errors)
    {
        var clock = root.GetComponentInChildren<FondaClock>(true);
        var spawner = root.GetComponentInChildren<CustomerSpawner>(true);
        var shift = root.GetComponentInChildren<ShiftManager>(true);
        if (clock == null || spawner == null || shift == null)
        {
            Debug.LogError("[FondaMenuBuilder] Clock, spawner or shift manager not found.");
            errors.Add("Main menu NOT built: clock, spawner or shift manager not found.");
            return;
        }

        EnsureEventSystem();

        var menuGo = new GameObject("MainMenu");
        menuGo.transform.SetParent(root, false);
        var menu = menuGo.AddComponent<MainMenu>();

        var rect = WorldCanvas(menuGo.transform, "Board", BoardPosition, BoardSize);
        var board = rect.gameObject;

        Panel(rect, "Frame", Vector2.zero, BoardSize, Wood);
        Panel(rect, "Slate", Vector2.zero, BoardSize - Vector2.one * FrameWidth * 2f, Slate);

        var mainPage = Page(rect, "MainPage");
        Label(mainPage, "Title", "La Fonda de la Abuela", new Vector2(0f, 170f), new Vector2(800f, 100f), 68f);
        Label(mainPage, "Subtitle", "Turno de tarde", new Vector2(0f, 95f), new Vector2(800f, 60f), 36f);
        var start = MakeButton(mainPage, "StartButton", "Empezar turno", new Vector2(0f, -40f));
        var howTo = MakeButton(mainPage, "HowToButton", "Cómo jugar", new Vector2(0f, -170f));

        var howToPage = Page(rect, "HowToPage");
        Label(howToPage, "Title", "Cómo jugar", new Vector2(0f, 215f), new Vector2(800f, 80f), 56f);
        var steps = Label(howToPage, "Steps", HowToText, new Vector2(0f, 10f), new Vector2(760f, 300f), 32f);
        steps.alignment = TextAlignmentOptions.TopLeft;
        var back = MakeButton(howToPage, "BackButton", "Volver", new Vector2(0f, -200f));

        var replayRect = WorldCanvas(menuGo.transform, "Replay", ReplayPosition, ReplaySize);
        Panel(replayRect, "Frame", Vector2.zero, ReplaySize, Wood);
        var replay = MakeButton(replayRect, "ReplayButton", "Volver a jugar", Vector2.zero);

        var so = new SerializedObject(menu);
        so.FindProperty("clock").objectReferenceValue = clock;
        so.FindProperty("spawner").objectReferenceValue = spawner;
        so.FindProperty("board").objectReferenceValue = board;
        so.FindProperty("mainPage").objectReferenceValue = mainPage.gameObject;
        so.FindProperty("howToPage").objectReferenceValue = howToPage.gameObject;
        so.FindProperty("startButton").objectReferenceValue = start;
        so.FindProperty("howToButton").objectReferenceValue = howTo;
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("shift").objectReferenceValue = shift;
        so.FindProperty("replayPanel").objectReferenceValue = replayRect.gameObject;
        so.FindProperty("replayButton").objectReferenceValue = replay;
        so.ApplyModifiedPropertiesWithoutUndo();

        howToPage.gameObject.SetActive(false);
        replayRect.gameObject.SetActive(false);
    }

    /// <summary>A canvas in the room; with no rotation it reads from the player's side.</summary>
    static RectTransform WorldCanvas(Transform parent, string name, Vector3 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(TrackedDeviceGraphicRaycaster)); // mouse in the editor, controllers in VR
        go.transform.SetParent(parent, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        var rect = (RectTransform)go.transform;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one * UnitScale;
        rect.localPosition = position;
        return rect;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindObjectsByType<EventSystem>().Length > 0) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
    }

    static RectTransform Child(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static RectTransform Page(Transform parent, string name) => Child(parent, name, Vector2.zero, BoardSize);

    static Image Panel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var image = Child(parent, name, position, size).gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    static TextMeshProUGUI Label(Transform parent, string name, string text, Vector2 position, Vector2 size, float fontSize)
    {
        var label = Child(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = Chalk;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    static Button MakeButton(Transform parent, string name, string text, Vector2 position)
    {
        var image = Panel(parent, name, position, new Vector2(420f, 100f), ButtonColor);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.93f, 0.60f); // pointed at
        colors.pressedColor = new Color(0.75f, 0.65f, 0.45f);
        button.colors = colors;
        var label = Label(image.transform, "Text", text, Vector2.zero, new Vector2(400f, 90f), 44f);
        label.color = Ink;
        return button;
    }
}
