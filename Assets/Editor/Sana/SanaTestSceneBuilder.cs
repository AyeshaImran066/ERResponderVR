// Builds Sana's private test scene Assets/Scenes/Test/Test_Sana.unity: the same Trauma Bay room as
// ER_TraumaBay (at the world origin), plus its own XR rig, virtual hands, Interaction Manager,
// EventSystem, XR Device Simulator and one real-time test light. Re-running it overwrites only Test_Sana.
// Week 3: also a SessionData in Systems (in the main app that lives in ER_Persistent).
// Test_Sana is not added to Build Settings.
// Menu: Tools > ER Responder > Sana > 4. Build Test_Sana Scene
using System.IO;
using System.Linq;
using ERResponder.Session;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class SanaTestSceneBuilder
{
    [MenuItem("Tools/ER Responder/Sana/4. Build Test_Sana Scene", priority = 4)]
    static void BuildMenu()
    {
        var report = new SanaReport("Build Test_Sana");
        Build(report);
        report.Finish();
    }

    public static bool Build(SanaReport report)
    {
        report.Section("Build Test_Sana");
        string path = SanaPaths.TestScene;
        SanaPaths.AssertOwned(path);
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            report.Error("Cancelled: open scenes have unsaved changes");
            return false;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var systems = new GameObject("Systems");
        new GameObject("XR Interaction Manager", typeof(XRInteractionManager)).transform.SetParent(systems.transform);
        new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule)).transform.SetParent(systems.transform);

        // Week 3: the session recorder, as it will sit in ER_Persistent/Systems.
        var session = new GameObject("SessionData", typeof(SessionData));
        session.transform.SetParent(systems.transform);
        var so = new SerializedObject(session.GetComponent<SessionData>());
        so.FindProperty("m_Settings").objectReferenceValue = SanaBuildUtil.SessionSettingsAsset(report);
        so.ApplyModifiedPropertiesWithoutUndo();

        // Test-only light; ER_TraumaBay itself only has baked lights.
        var lightGo = new GameObject("Test Key Light (test scene only)", typeof(Light));
        lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        var light = lightGo.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.05f;
        light.shadows = LightShadows.None;

        var room = new GameObject(TraumaBaySceneBuilder.RootName);   // at the origin in the test scene
        TraumaBaySceneBuilder.Populate(room.transform, report);

        BuildRig(TraumaBayLayout.StandPoint, TraumaBayLayout.StandYaw, report);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if (!report.Check(EditorSceneManager.SaveScene(scene, path), $"Saved {path}")) return false;
        AssetDatabase.SaveAssets();

        TraumaBaySceneBuilder.ValidateScene(scene, isTestScene: true, report);
        report.Check(!EditorBuildSettings.scenes.Any(s => s.path == path), "Test_Sana is not in Build Settings");
        return report.ok;
    }

    // Same rig setup as ER_Persistent (ERSceneBuilder) and Test_Musab: starter XR Origin, the
    // team's virtual hands on both controllers, 15 degree snap turn, simulator tagged EditorOnly.
    static void BuildRig(Vector3 position, float yaw, SanaReport report)
    {
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SanaPaths.RigOriginPrefab);
        if (!report.Check(rigPrefab != null, $"XR rig prefab found ({SanaPaths.RigOriginPrefab})")) return;

        var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
        rig.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        AttachHand(rig, "Left Controller", SanaPaths.LeftHandPrefab, report);
        AttachHand(rig, "Right Controller", SanaPaths.RightHandPrefab, report);
        ConfigureTurning(rig);

        var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SanaPaths.SimulatorPrefab);
        if (report.Check(simPrefab != null, $"XR Device Simulator prefab found ({SanaPaths.SimulatorPrefab})"))
        {
            var sim = (GameObject)PrefabUtility.InstantiatePrefab(simPrefab);
            sim.tag = "EditorOnly";
        }
    }

    static void AttachHand(GameObject rig, string controllerName, string handPrefabPath, SanaReport report)
    {
        var controller = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == controllerName);
        var handPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(handPrefabPath);
        if (!report.Check(controller != null && handPrefab != null, $"{controllerName} found and {handPrefabPath} loaded")) return;

        foreach (var t in controller.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("XR Controller ") || t.name == "UniversalController")
                t.gameObject.SetActive(false);

        var hand = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, controller);
        hand.transform.localPosition = Vector3.zero;
        hand.transform.localRotation = Quaternion.identity;
    }

    static void ConfigureTurning(GameObject rig)
    {
        foreach (var snap in rig.GetComponentsInChildren<SnapTurnProvider>(true))
        {
            snap.turnAmount = 15f;   // same as the team rig (ERSceneBuilder)
            snap.enableTurnAround = false;
        }
        foreach (var mb in rig.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || mb.GetType().Name != "ControllerInputActionManager") continue;
            var so = new SerializedObject(mb);
            var p = so.FindProperty("m_SmoothTurnEnabled");
            if (p != null) { p.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
