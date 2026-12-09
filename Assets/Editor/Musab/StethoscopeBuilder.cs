// Builds the stethoscope prefab and adds it, with the patient's heart and lung sounds, to Test_Musab.
// Menu: Tools > ER Responder > Musab > 6. Build Stethoscope Prefab
using System.IO;
using System.Linq;
using ERResponder.Instruments;
using UnityEditor;
using UnityEngine;

public static class StethoscopeBuilder
{
    const string PrefabDir = "Assets/Prefabs/Instruments/Stethoscope";
    public const string PrefabPath = PrefabDir + "/Stethoscope.prefab";

    [MenuItem("Tools/ER Responder/Musab/6. Build Stethoscope Prefab")]
    static void BuildPrefabMenu() => BuildPrefab();

    public static GameObject BuildPrefab()
    {
        Directory.CreateDirectory(PrefabDir);
        var steel = MusabMeshGen.Metal("StethoscopeSteel", new Color(0.76f, 0.78f, 0.81f), 0.85f, 0.9f);
        var rubber = MusabBuildUtil.Mat("StethoscopeRubber", new Color(0.10f, 0.10f, 0.12f), 0.30f);
        var membrane = MusabBuildUtil.Mat("StethoscopeMembrane", new Color(0.22f, 0.23f, 0.25f), 0.55f);

        // Chest piece: the part the user holds and places on the chest. Root = centre of the diaphragm.
        var root = new GameObject("Stethoscope");
        var bodyMesh = MusabMeshGen.Lathe("StethChestPiece", new[] {
            new Vector2(0f, 0f), new Vector2(0.022f, 0f), new Vector2(0.023f, 0.002f), new Vector2(0.023f, 0.008f),
            new Vector2(0.020f, 0.011f), new Vector2(0.008f, 0.014f), new Vector2(0f, 0.015f) }, 16);
        MusabMeshGen.Part("ChestPiece", root.transform, bodyMesh, steel, Vector3.zero, Quaternion.identity);
        var membraneMesh = MusabMeshGen.Lathe("StethMembrane", new[] { new Vector2(0f, 0f), new Vector2(0.0205f, 0f) }, 16);
        MusabMeshGen.Part("Diaphragm", root.transform, membraneMesh, membrane, new Vector3(0f, -0.0006f, 0f), Quaternion.identity);
        var rimMesh = MusabMeshGen.Lathe("StethRim", new[] {
            new Vector2(0.0225f, 0.0006f), new Vector2(0.0248f, 0.001f), new Vector2(0.0248f, 0.0055f), new Vector2(0.0225f, 0.006f) }, 16);
        MusabMeshGen.Part("Rim", root.transform, rimMesh, rubber, Vector3.zero, Quaternion.identity);
        var stemPath = new[] { new Vector3(0f, 0.013f, 0f), new Vector3(0f, 0.026f, 0f), new Vector3(0f, 0.036f, 0.006f),
                               new Vector3(0f, 0.044f, 0.016f), new Vector3(0f, 0.048f, 0.028f) };
        MusabMeshGen.Part("Stem", root.transform, MusabMeshGen.Tube("StethStem", stemPath, 0.0035f, 6), steel, Vector3.zero, Quaternion.identity);
        var chestPort = new GameObject("TubePort");
        chestPort.transform.SetParent(root.transform, false);
        chestPort.transform.localPosition = new Vector3(0f, 0.048f, 0.030f);

        // Ear tubes and earpieces. They detach at start and hang around the user's neck while listening.
        var headset = new GameObject("Headset");
        headset.transform.SetParent(root.transform, false);
        headset.transform.localPosition = new Vector3(-0.04f, 0.003f, -0.01f);
        headset.transform.localRotation = Quaternion.Euler(90f, -90f, 0f);
        MusabMeshGen.Part("Yoke", headset.transform, MusabMeshGen.Tube("StethYoke",
            new[] { Vector3.zero, new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.056f, 0f) }, 0.0045f, 6), rubber, Vector3.zero, Quaternion.identity);
        var arm = new[] { new Vector3(0f, 0.055f, 0f), new Vector3(0.012f, 0.07f, 0f), new Vector3(0.035f, 0.10f, 0.005f),
                          new Vector3(0.06f, 0.15f, 0.01f), new Vector3(0.072f, 0.20f, 0.015f), new Vector3(0.07f, 0.245f, 0.025f),
                          new Vector3(0.06f, 0.27f, 0.04f) };
        var left = arm.Select(v => new Vector3(-v.x, v.y, v.z)).ToArray();
        MusabMeshGen.Part("EarTubeRight", headset.transform, MusabMeshGen.Tube("StethEarTubeR", arm, 0.0025f, 5), steel, Vector3.zero, Quaternion.identity);
        MusabMeshGen.Part("EarTubeLeft", headset.transform, MusabMeshGen.Tube("StethEarTubeL", left, 0.0025f, 5), steel, Vector3.zero, Quaternion.identity);
        MusabMeshGen.Part("Spring", headset.transform, MusabMeshGen.Tube("StethSpring",
            new[] { new Vector3(-0.047f, 0.12f, 0.008f), new Vector3(0f, 0.123f, 0.003f), new Vector3(0.047f, 0.12f, 0.008f) }, 0.0022f, 5),
            steel, Vector3.zero, Quaternion.identity);
        var tipMesh = MusabMeshGen.Lathe("StethEarTip", new[] {
            new Vector2(0f, 0f), new Vector2(0.004f, 0f), new Vector2(0.0055f, 0.004f), new Vector2(0.004f, 0.009f), new Vector2(0f, 0.010f) }, 8);
        MusabMeshGen.Part("EarTipRight", headset.transform, tipMesh, rubber, arm[arm.Length - 1],
            Quaternion.FromToRotation(Vector3.up, new Vector3(-0.7f, 0f, 0.7f)));
        MusabMeshGen.Part("EarTipLeft", headset.transform, tipMesh, rubber, left[left.Length - 1],
            Quaternion.FromToRotation(Vector3.up, new Vector3(0.7f, 0f, 0.7f)));
        var headsetPort = new GameObject("TubePort");
        headsetPort.transform.SetParent(headset.transform, false);
        var wearable = headset.AddComponent<StethoscopeHeadset>();

        // Rubber tube from the chest piece to the yoke, redrawn every frame.
        var tube = new GameObject("Tube", typeof(LineRenderer));
        tube.transform.SetParent(root.transform, false);
        var line = tube.GetComponent<LineRenderer>();
        line.sharedMaterial = rubber;
        line.widthMultiplier = 0.008f;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        var link = tube.AddComponent<TubeLink>();
        link.from = chestPort.transform;
        link.to = headsetPort.transform;
        link.sag = 0.12f;
        link.sagPerMetre = 0.2f;

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.045f, 0f);
        box.size = new Vector3(0.05f, 0.11f, 0.05f);
        root.AddComponent<Rigidbody>().mass = 0.15f;
        MusabBuildUtil.MakeGrabbable(root);
        root.AddComponent<Instrument>().kind = InstrumentKind.Stethoscope;

        var instrument = root.GetComponent<Instrument>();
        wearable.chestPiece = instrument;
        var scope = root.AddComponent<Stethoscope>();
        scope.heartSource = MusabBuildUtil.AddAudio(root, false);
        scope.lungSource = MusabBuildUtil.AddAudio(root, false);
        scope.heartSource.loop = scope.lungSource.loop = true;
        scope.defaultHeartClip = MusabBuildUtil.Clip("HeartNormal.wav");
        scope.defaultLungClip = MusabBuildUtil.Clip("LungsClear.wav");

        int tris = MusabBuildUtil.CountTriangles(root);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[StethoscopeBuilder] Saved {PrefabPath} ({tris} triangles, budget 2000)");
        return prefab;
    }

    [MusabTestSceneStep(30)]
    public static void AddToTestScene()
    {
        var prefab = BuildPrefab();
        if (prefab == null) return;

        var scope = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        scope.transform.position = new Vector3(0.86f, 0.775f, 0.33f); // on the trolley top

        // This patient is tachycardic with a wheeze, so the sounds differ from the stethoscope's defaults.
        var patient = GameObject.Find("Patient");
        if (patient != null && patient.GetComponent<PatientSounds>() == null)
        {
            var sounds = patient.AddComponent<PatientSounds>();
            sounds.heartClip = MusabBuildUtil.Clip("HeartFast.wav");
            sounds.lungClip = MusabBuildUtil.Clip("LungsWheeze.wav");
            sounds.heartNote = "120 bpm, fast";
            sounds.lungNote = "wheeze on breathing out";
        }
    }
}
