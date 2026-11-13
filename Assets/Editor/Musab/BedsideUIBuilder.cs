// Builds the bedside UI box prefab and places one beside the bed in Test_Musab.
// Menu: Tools > ER Responder > Musab > 5. Build Bedside UI Prefab
using System.IO;
using ERResponder.Instruments;
using ERResponder.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class BedsideUIBuilder
{
    public const string PrefabPath = "Assets/UI/BedsideUIBox.prefab";

    // World-space canvas: 800 x 600 canvas units at 0.0005 m per unit = 0.40 m x 0.30 m.
    const float k_Scale = 0.0005f;

    static readonly Color k_Background = new Color(0.07f, 0.11f, 0.15f, 1f);
    static readonly Color k_Header = new Color(0.10f, 0.33f, 0.42f, 1f);
    static readonly Color k_TextMain = new Color(0.93f, 0.96f, 0.97f, 1f);
    static readonly Color k_TextDim = new Color(0.62f, 0.76f, 0.82f, 1f);
    static readonly Color k_Warning = new Color(0.72f, 0.14f, 0.12f, 1f);

    [MenuItem("Tools/ER Responder/Musab/5. Build Bedside UI Prefab")]
    static void BuildPrefabMenu() => BuildPrefab();

    public static GameObject BuildPrefab()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        var root = CreateBox();
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[BedsideUIBuilder] Saved {PrefabPath}");
        return prefab;
    }

    static GameObject CreateBox()
    {
        var root = CreateCanvas("BedsideUIBox", new Vector2(800f, 600f));
        var canvas = root.transform;

        Panel("Background", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, k_Background);
        var header = Panel("Header", canvas, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -90f), Vector2.zero, k_Header);
        var title = Label("Title", header.transform, "Patient", 46, FontStyle.Bold, k_TextMain, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(28f, 0f), new Vector2(-28f, 0f));

        Label("PromptCaption", canvas, "NEXT STEP", 24, FontStyle.Bold, k_TextDim, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -140f), new Vector2(-28f, -104f));
        var prompt = Label("Prompt", canvas, "", 36, FontStyle.Normal, k_TextMain, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -260f), new Vector2(-28f, -142f));

        Label("ReadingsCaption", canvas, "READINGS", 24, FontStyle.Bold, k_TextDim, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -308f), new Vector2(-28f, -272f));
        var readings = Label("Readings", canvas, "", 38, FontStyle.Normal, k_TextMain, TextAnchor.UpperLeft,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(28f, 96f), new Vector2(-28f, -312f));

        var warningPanel = Panel("WarningPanel", canvas, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 90f), k_Warning);
        var warning = Label("Warning", warningPanel.transform, "", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(28f, 0f), new Vector2(-28f, 0f));

        var box = root.AddComponent<BedsideUIBox>();
        box.titleText = title;
        box.promptText = prompt;
        box.readingsText = readings;
        box.warningText = warning;
        box.warningPanel = warningPanel;
        return root;
    }

    // ------------------------------------------------------------ shared UI helpers (also used by the tutorial)

    public static GameObject CreateCanvas(string name, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f; // keeps world-space text sharp
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one * k_Scale;
        return go;
    }

    public static GameObject Panel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        Place(go, parent, anchorMin, anchorMax, offsetMin, offsetMax);
        var image = go.GetComponent<Image>();
        image.color = color; // fully opaque, per the project rules
        image.raycastTarget = false;
        return go;
    }

    public static Text Label(string name, Transform parent, string text, int size, FontStyle style, Color color, TextAnchor anchor,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        Place(go, parent, anchorMin, anchorMax, offsetMin, offsetMax);
        var t = go.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        return t;
    }

    static void Place(GameObject go, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    // ------------------------------------------------------------ test scene

    [MusabTestSceneStep(20)]
    public static void AddToTestScene()
    {
        var prefab = BuildPrefab();
        var patient = GameObject.Find("Patient");
        if (prefab == null || patient == null) return;

        // Head end of the bed, on the far side from the user, about an arm's length from the trolley.
        var box = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        box.name = "BedsideUIBox (Patient 1)";
        box.transform.position = new Vector3(-0.10f, 1.30f, -0.20f);

        var binder = box.AddComponent<BedsideUIBinder>();
        binder.box = box.GetComponent<BedsideUIBox>();
        binder.patientRoot = patient.transform;
        binder.bpMachine = Object.FindAnyObjectByType<BPMachine>();
        binder.patientName = "Patient 1";
    }
}
