// Fills Sana's existing ER_TraumaBay scene with the room blockout, furniture and instruments.
// It opens the committed scene (it never creates a new one), so the scene file and its .meta GUID
// stay the same and Build Settings keep working. It only replaces the groups it generated itself:
//   TraumaBay_Root/Environment/Blockout, Props/Furniture, Props/TrolleyItems, Lighting/RoomLights,
//   Lighting/LightProbes, Patients/Wound (Week 2: the WoundSite)
// Anything else, including the rest of TraumaBay_Root/Patients, is left alone.
// The room scene holds no rig, camera, Interaction Manager or EventSystem: ER_Persistent provides them.
// Menu: Tools > ER Responder > Sana > 3. Build ER_TraumaBay Scene
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using M = SanaBuildUtil.Mats;

public static class TraumaBaySceneBuilder
{
    public const string RootName = "TraumaBay_Root";
    static readonly string[] GeneratedGroups =
        { "Environment/Blockout", "Props/Furniture", "Props/TrolleyItems", "Lighting/RoomLights", "Lighting/LightProbes", "Patients/Wound" };

    [MenuItem("Tools/ER Responder/Sana/3. Build ER_TraumaBay Scene", priority = 3)]
    static void BuildMenu()
    {
        var report = new SanaReport("Build ER_TraumaBay");
        Build(report);
        report.Finish();
    }

    public static bool Build(SanaReport report)
    {
        report.Section("Build ER_TraumaBay");
        string path = SanaPaths.TraumaBayScene;
        SanaPaths.AssertOwned(path);

        if (!report.Check(AssetDatabase.AssetPathToGUID(path) == SanaPaths.TraumaBaySceneGuid,
                $"{path} exists with GUID {SanaPaths.TraumaBaySceneGuid}"))
            return false;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            report.Error("Cancelled: open scenes have unsaved changes");
            return false;
        }

        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (root == null)
        {
            report.Warn($"{RootName} was missing; created it");
            root = new GameObject(RootName);
        }
        root.transform.SetPositionAndRotation(TraumaBayLayout.RoomOrigin, Quaternion.Euler(0f, TraumaBayLayout.RoomYaw, 0f));
        root.transform.localScale = Vector3.one;

        Populate(root.transform, report);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!report.Check(EditorSceneManager.SaveScene(scene), $"Saved {path}")) return false;
        report.Check(AssetDatabase.AssetPathToGUID(path) == SanaPaths.TraumaBaySceneGuid, "ER_TraumaBay GUID unchanged after saving");
        ValidateScene(scene, isTestScene: false, report);
        return report.ok;
    }

    /// <summary>
    /// Rebuilds the generated groups under a TraumaBay_Root. Shared with Test_Sana so both scenes
    /// always have the same room.
    /// </summary>
    public static void Populate(Transform root, SanaReport report)
    {
        foreach (var g in GeneratedGroups)
        {
            var existing = root.Find(g);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
        }
        var environment = Ensure(root, "Environment");
        var props = Ensure(root, "Props");
        var lighting = Ensure(root, "Lighting");
        var patients = Ensure(root, "Patients");   // patient model (not Sana's builders) and the wound

        BuildBlockout(SanaBuildUtil.Group("Blockout", environment).transform);
        var trolley = BuildFurniture(SanaBuildUtil.Group("Furniture", props).transform, report);
        if (trolley != null) BuildTrolleyItems(SanaBuildUtil.Group("TrolleyItems", props).transform, trolley, report);
        BuildLighting(lighting, report);

        // Week 2: the wound, on the bed for now (provisional, see TraumaBayLayout.WoundPosition).
        var wound = SanaBuildUtil.Group("Wound", patients).transform;
        Place("WoundSite", SanaPaths.EnvironmentPrefab("WoundSite"), wound,
            wound.InverseTransformPoint(root.TransformPoint(TraumaBayLayout.WoundPosition)), TraumaBayLayout.WoundYaw, report);
    }

    static Transform Ensure(Transform parent, string name)
    {
        var t = parent.Find(name);
        return t != null ? t : SanaBuildUtil.Group(name, parent).transform;
    }

    // ------------------------------------------------------------ room shell (door in the -Z wall)

    static void BuildBlockout(Transform parent)
    {
        float w = TraumaBayLayout.RoomWidthX, d = TraumaBayLayout.RoomDepthZ;
        float h = TraumaBayLayout.WallHeight, t = TraumaBayLayout.WallThickness;
        float door = TraumaBayLayout.DoorWidth, doorH = TraumaBayLayout.DoorHeight;

        SanaBuildUtil.Shape(PrimitiveType.Cube, "Floor", parent, new Vector3(0f, -0.05f, 0f), new Vector3(w + 2 * t, 0.1f, d + 2 * t), M.Floor, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Wall_North", parent, new Vector3(0f, h / 2f, d / 2f + t / 2f), new Vector3(w + 2 * t, h, t), M.Wall, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Wall_East", parent, new Vector3(w / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, d), M.Wall, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Wall_West", parent, new Vector3(-w / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, d), M.Wall, true);

        float side = (w + 2 * t - door) / 2f;
        float z = -d / 2f - t / 2f;
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Wall_South_Left", parent, new Vector3(-(door / 2f + side / 2f), h / 2f, z), new Vector3(side, h, t), M.Wall, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Wall_South_Right", parent, new Vector3(door / 2f + side / 2f, h / 2f, z), new Vector3(side, h, t), M.Wall, true);
        SanaBuildUtil.Shape(PrimitiveType.Cube, "Door_Lintel", parent, new Vector3(0f, (doorH + h) / 2f, z), new Vector3(door, h - doorH, t), M.Wall, true);

        SanaBuildUtil.SetStatic(parent.gameObject);
    }

    // ------------------------------------------------------------ furniture and instruments

    static Transform BuildFurniture(Transform parent, SanaReport report)
    {
        Place("HospitalBed", SanaPaths.EnvironmentPrefab("HospitalBed"), parent, TraumaBayLayout.BedPosition, TraumaBayLayout.BedYaw, report);
        Place("WasteBin", SanaPaths.EnvironmentPrefab("WasteBin"), parent, TraumaBayLayout.BinPosition, TraumaBayLayout.BinYaw, report);
        var trolley = Place("MedicalTrolley", SanaPaths.EnvironmentPrefab("MedicalTrolley"), parent,
            TraumaBayLayout.TrolleyPosition, TraumaBayLayout.TrolleyYaw, report);
        return trolley != null ? trolley.transform : null;
    }

    static void BuildTrolleyItems(Transform parent, Transform trolley, SanaReport report)
    {
        // Positions are given on the trolley top; a 2 mm lift stops objects starting inside the tray.
        Vector3 OnTop(Vector3 p) => parent.InverseTransformPoint(
            trolley.TransformPoint(new Vector3(p.x, TraumaBayLayout.TrolleyTop + 0.002f, p.z)));
        float yaw = TraumaBayLayout.TrolleyYaw;

        Place("PyodineBowl", SanaPaths.EnvironmentPrefab("PyodineBowl"), parent, OnTop(TraumaBayLayout.BowlOnTrolley), yaw, report);
        Place("Forceps", SanaPaths.InstrumentPrefab("Forceps"), parent, OnTop(TraumaBayLayout.ForcepsOnTrolley), yaw, report);
        Place("Bandage", SanaPaths.InstrumentPrefab("Bandage"), parent, OnTop(TraumaBayLayout.BandageOnTrolley), yaw, report);
        Place("Gloves", SanaPaths.InstrumentPrefab("Gloves"), parent, OnTop(TraumaBayLayout.GlovesOnTrolley), yaw + TraumaBayLayout.GlovesYawOnTrolley, report);
        for (int i = 0; i < TraumaBayLayout.CottonOnTrolley.Length; i++)
        {
            var go = Place("CottonBall", SanaPaths.InstrumentPrefab("CottonBall"), parent, OnTop(TraumaBayLayout.CottonOnTrolley[i]), yaw, report);
            if (go != null) go.name = $"CottonBall_{i + 1}";
        }
    }

    static GameObject Place(string label, string prefabPath, Transform parent, Vector3 localPos, float yaw, SanaReport report)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            report.Error($"{label}: prefab missing at {prefabPath}; build the prefabs first");
            return null;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    // ------------------------------------------------------------ lighting (baked only)

    static void BuildLighting(Transform lighting, SanaReport report)
    {
        // Project rule: at most one real-time light overall and no real-time shadows. The room uses
        // baked lights only; they light the room once someone bakes lightmaps.
        var lights = SanaBuildUtil.Group("RoomLights", lighting).transform;
        foreach (var z in new[] { -0.8f, 0.9f })
        {
            var go = new GameObject(z < 0 ? "CeilingLight_Door" : "CeilingLight_Bed", typeof(Light));
            go.transform.SetParent(lights, false);
            go.transform.localPosition = new Vector3(0f, TraumaBayLayout.WallHeight - 0.15f, z);
            var light = go.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = 4.5f;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        // Light probes so moving instruments pick up the baked lighting.
        var probesGo = SanaBuildUtil.Group("LightProbes", lighting);
        var probes = probesGo.AddComponent<LightProbeGroup>();
        var positions = new System.Collections.Generic.List<Vector3>();
        foreach (var x in new[] { -1.5f, 0f, 1.5f })
        foreach (var y in new[] { 0.3f, 1.2f, 2.2f })
        foreach (var z in new[] { -1.5f, 0f, 1.5f })
            positions.Add(new Vector3(x, y, z));
        probes.probePositions = positions.ToArray();
        report.Info($"Lighting: 2 baked point lights, {positions.Count} light probes (lightmaps not baked yet)");
    }

    // ------------------------------------------------------------ validation

    /// <summary>Checks a scene built from the Trauma Bay layout. The room scene must not contain rig systems.</summary>
    public static void ValidateScene(Scene scene, bool isTestScene, SanaReport report)
    {
        report.Section($"Scene {scene.path}");
        var roots = scene.GetRootGameObjects();
        var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
        T[] Find<T>() where T : Component => all.SelectMany(g => g.GetComponents<T>()).ToArray();

        var room = roots.FirstOrDefault(g => g.name == RootName);
        if (!report.Check(room != null, $"has {RootName}")) return;

        if (!isTestScene)
            report.Check(Vector3.Distance(room.transform.position, TraumaBayLayout.RoomOrigin) < 0.001f,
                $"{RootName} at provisional room origin {TraumaBayLayout.RoomOrigin}");

        foreach (var g in GeneratedGroups.Append("Patients"))
            report.Check(room.transform.Find(g) != null, $"has {RootName}/{g}");

        string[] required = { "HospitalBed", "MedicalTrolley", "WasteBin", "PyodineBowl", "Forceps", "Bandage", "Gloves", "CottonBall_1", "WoundSite" };
        foreach (var name in required)
        {
            var t = SanaBuildUtil.FindDeep(room.transform, name);
            report.Check(t != null && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject), $"has prefab instance {name}");
        }

        report.Check(all.Sum(g => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g)) == 0, "no missing scripts");
        report.Check(all.All(g => !PrefabUtility.IsPrefabAssetMissing(g)), "no missing prefab assets");

        // Counted by type name so this file does not need a compile-time reference to Unity.XR.CoreUtils
        // or to Ayesha's rig scripts (the same approach the PlayMode smoke test uses for the hands).
        int CountByTypeName(string typeName) =>
            all.SelectMany(g => g.GetComponents<MonoBehaviour>()).Count(m => m != null && m.GetType().Name == typeName);

        var lights = Find<Light>();
        var realtime = lights.Where(l => l.lightmapBakeType != LightmapBakeType.Baked).ToArray();
        report.Check(lights.All(l => l.shadows == LightShadows.None), "no lights cast real-time shadows");

        if (isTestScene)
        {
            report.Check(realtime.Length <= 1, $"at most one real-time light ({realtime.Length})");
            report.Check(CountByTypeName("XROrigin") == 1, "has one XR Origin");
            report.Check(Find<XRInteractionManager>().Length == 1, "has one XR Interaction Manager");
            int hands = CountByTypeName("ControllerHandPose");
            report.Check(hands == 2, $"has both virtual hands ({hands})");
        }
        else
        {
            // ER_Persistent supplies these; a second copy would break interaction and the smoke test.
            report.Check(realtime.Length == 0, $"no real-time lights in the room scene ({realtime.Length})");
            report.Check(CountByTypeName("XROrigin") == 0, "no XR Origin in the room scene");
            report.Check(Find<XRInteractionManager>().Length == 0, "no XR Interaction Manager in the room scene");
            report.Check(Find<EventSystem>().Length == 0, "no EventSystem in the room scene");
            report.Check(Find<Camera>().Length == 0 && Find<AudioListener>().Length == 0, "no Camera or AudioListener in the room scene");

            var inBuild = EditorBuildSettings.scenes.Any(s => s.path == SanaPaths.TraumaBayScene && s.enabled);
            report.Check(inBuild, "ER_TraumaBay is still enabled in Build Settings");
        }
    }
}
