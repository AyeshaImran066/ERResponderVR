// Builds the tutorial station prefab (practice block, pedestal and instruction panel) and
// places it beside the user's start position in Test_Musab.
// Menu: Tools > ER Responder > Musab > 7. Build Tutorial Prefab
using System.IO;
using ERResponder.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class TutorialBuilder
{
    const string PrefabDir = "Assets/Prefabs/Environment/Tutorial";
    public const string PrefabPath = PrefabDir + "/TutorialStation.prefab";

    [MenuItem("Tools/ER Responder/Musab/7. Build Tutorial Prefab")]
    static void BuildPrefabMenu() => BuildPrefab();

    public static GameObject BuildPrefab()
    {
        Directory.CreateDirectory(PrefabDir);
        var steel = MusabBuildUtil.Mat("TestTrolleySteel", new Color(0.62f, 0.64f, 0.67f), 0.60f);
        var orange = MusabBuildUtil.Mat("TutorialBlockOrange", new Color(0.95f, 0.55f, 0.20f), 0.40f);

        var root = new GameObject("TutorialStation");

        // Pedestal with its top at 0.9 m, a comfortable reach when standing.
        MusabBuildUtil.Shape(PrimitiveType.Cube, "Pedestal", root.transform,
            new Vector3(0f, 0.45f, 0f), new Vector3(0.32f, 0.90f, 0.32f), steel, true);

        var block = new GameObject("Practice Block");
        block.transform.SetParent(root.transform, false);
        block.transform.localPosition = new Vector3(0f, 0.945f, 0f);
        var body = MusabBuildUtil.Shape(PrimitiveType.Cube, "Body", block.transform,
            Vector3.zero, Vector3.one * 0.08f, orange);
        block.AddComponent<BoxCollider>().size = Vector3.one * 0.08f;
        block.AddComponent<Rigidbody>().mass = 0.2f;
        var grab = MusabBuildUtil.MakeGrabbable(block);

        // Instruction panel behind the pedestal, at eye level: 0.50 m x 0.25 m.
        var panel = BedsideUIBuilder.CreateCanvas("Instruction Panel", new Vector2(1000f, 500f));
        panel.transform.SetParent(root.transform, false);
        panel.transform.localPosition = new Vector3(0f, 1.45f, 0.30f);
        BedsideUIBuilder.Panel("Background", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            new Color(0.07f, 0.11f, 0.15f, 1f));
        var header = BedsideUIBuilder.Panel("Header", panel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -100f), Vector2.zero, new Color(0.10f, 0.33f, 0.42f, 1f));
        BedsideUIBuilder.Label("Title", header.transform, "Tutorial", 50, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
            Vector2.zero, new Vector2(0.6f, 1f), new Vector2(32f, 0f), Vector2.zero);
        Text progress = BedsideUIBuilder.Label("Progress", header.transform, "Step 1 of 3", 36, FontStyle.Normal,
            new Color(0.80f, 0.90f, 0.94f, 1f), TextAnchor.MiddleRight,
            new Vector2(0.6f, 0f), Vector2.one, Vector2.zero, new Vector2(-32f, 0f));
        Text stepText = BedsideUIBuilder.Label("Step", panel.transform, "", 46, FontStyle.Normal,
            new Color(0.93f, 0.96f, 0.97f, 1f), TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(32f, 24f), new Vector2(-32f, -124f));

        var station = root.AddComponent<TutorialStation>();
        station.practiceObject = grab;
        station.practiceRenderer = body.GetComponent<Renderer>();
        station.stepText = stepText;
        station.progressText = progress;
        station.audioSource = MusabBuildUtil.AddAudio(root, true);
        station.stepClip = MusabBuildUtil.Clip("Snap.wav");

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TutorialBuilder] Saved {PrefabPath}");
        return prefab;
    }

    [MusabTestSceneStep(40)]
    public static void AddToTestScene()
    {
        var prefab = BuildPrefab();
        if (prefab == null) return;
        // To the user's right at the start position, panel facing them.
        var station = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        station.transform.SetPositionAndRotation(new Vector3(1.55f, 0f, 1.05f), Quaternion.Euler(0f, 100f, 0f));
    }
}
