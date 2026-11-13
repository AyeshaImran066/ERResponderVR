// Builds the stethoscope prefab and adds it, with the patient's heart and lung sounds, to Test_Musab.
// Menu: Tools > ER Responder > Musab > 6. Build Stethoscope Prefab
using System.IO;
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
        var steel = MusabBuildUtil.Mat("StethoscopeSteel", new Color(0.72f, 0.74f, 0.77f), 0.75f);
        var rubber = MusabBuildUtil.Mat("StethoscopeRubber", new Color(0.10f, 0.10f, 0.12f), 0.30f);

        // Chest piece only: the user holds it by the stem and the tubing is implied.
        var root = new GameObject("Stethoscope");
        MusabBuildUtil.Shape(PrimitiveType.Cylinder, "Diaphragm", root.transform,
            Vector3.zero, new Vector3(0.046f, 0.005f, 0.046f), steel);
        MusabBuildUtil.Shape(PrimitiveType.Cylinder, "Rim", root.transform,
            new Vector3(0f, 0.006f, 0f), new Vector3(0.050f, 0.003f, 0.050f), rubber);
        MusabBuildUtil.Shape(PrimitiveType.Cylinder, "Bell", root.transform,
            new Vector3(0f, 0.016f, 0f), new Vector3(0.026f, 0.008f, 0.026f), steel);
        MusabBuildUtil.Shape(PrimitiveType.Cylinder, "Stem", root.transform,
            new Vector3(0f, 0.045f, 0f), new Vector3(0.010f, 0.022f, 0.010f), steel);
        MusabBuildUtil.Shape(PrimitiveType.Cylinder, "TubeStub", root.transform,
            new Vector3(0f, 0.085f, 0f), new Vector3(0.008f, 0.020f, 0.008f), rubber);

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.045f, 0f);
        box.size = new Vector3(0.05f, 0.11f, 0.05f);
        root.AddComponent<Rigidbody>().mass = 0.15f;
        MusabBuildUtil.MakeGrabbable(root);
        root.AddComponent<Instrument>().kind = InstrumentKind.Stethoscope;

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
