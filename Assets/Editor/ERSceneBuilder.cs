// One-off builder that created the rig prefabs and the four ER scenes.
// Re-running it overwrites ER_Persistent and the hand prefabs, and only creates the
// room scenes if they don't exist yet, so it never wipes Maheen's or Sana's work.
using System.IO;
using System.Linq;
using ERResponder.Core;
using ERResponder.Dev;
using ERResponder.Rig;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class ERSceneBuilder
{
    const string XRI = "Assets/Samples/XR Interaction Toolkit/3.3.2";
    const string HandsSample = "Assets/Samples/XR Hands/1.7.3/HandVisualizer";
    const string RigOriginPrefab = XRI + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    const string SimulatorPrefab = XRI + "/XR Device Simulator/XR Device Simulator.prefab";
    const string InputActionsAsset = XRI + "/Starter Assets/XRI Default Input Actions.inputactions";

    const string ScenesDir = "Assets/Scenes";
    static readonly (string name, string root)[] RoomScenes =
    {
        ("ER_TriageBay", "TriageBay"), ("ER_Corridor", "Corridor"), ("ER_TraumaBay", "TraumaBay"),
    };

    [MenuItem("Tools/ER Responder/2. Build Rig And Scenes")]
    public static void BuildAll()
    {
        SetFixedTimestep();
        var skin = CreateMaterial("Assets/Materials/Rig/HandSkin.mat", new Color(0.87f, 0.70f, 0.58f), 0.35f);
        var left = CreateHandPrefab(ControllerHandPose.Handedness.Left, skin);
        var right = CreateHandPrefab(ControllerHandPose.Handedness.Right, skin);

        foreach (var (name, root) in RoomScenes) CreateRoomSceneIfMissing(name, root);
        BuildPersistentScene(left, right);
        SetBuildScenes();

        // Remove the template's sample scene; ER_Persistent replaces it.
        if (File.Exists("Assets/Scenes/SampleScene.unity")) AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");

        AssetDatabase.SaveAssets();
        LogHandCalibration();
        Debug.Log("[ERSceneBuilder] Done");
    }

    static void SetFixedTimestep()
    {
        var tm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset").FirstOrDefault();
        if (tm == null) return;
        var so = new SerializedObject(tm);
        var p = so.FindProperty("Fixed Timestep");
        if (p != null)
        {
            if (p.propertyType == SerializedPropertyType.Float) p.floatValue = 1f / 90f;
            else { var c = p.FindPropertyRelative("m_Count"); if (c != null) c.longValue = 1; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        Time.fixedDeltaTime = 1f / 90f;
    }

    static Material CreateMaterial(string path, Color color, float smoothness)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static InputActionProperty ActionRef(string mapAndAction)
    {
        var r = AssetDatabase.LoadAllAssetsAtPath(InputActionsAsset).OfType<InputActionReference>()
            .FirstOrDefault(x => x.action != null && $"{x.action.actionMap.name}/{x.action.name}" == mapAndAction);
        if (r == null) Debug.LogError($"[ERSceneBuilder] Input action not found: {mapAndAction}");
        return new InputActionProperty(r);
    }

    static GameObject CreateHandPrefab(ControllerHandPose.Handedness hand, Material skin)
    {
        string side = hand == ControllerHandPose.Handedness.Left ? "Left" : "Right";
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{HandsSample}/Models/{side}Hand.fbx");

        var root = new GameObject($"{side} Virtual Hand");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
        model.name = $"{side}HandModel";
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = Enumerable.Repeat(skin, r.sharedMaterials.Length).ToArray();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        var pose = root.AddComponent<ControllerHandPose>();
        pose.hand = hand;
        pose.model = model.transform;
        pose.gripValue = ActionRef($"XRI {side} Interaction/Select Value");
        pose.triggerValue = ActionRef($"XRI {side} Interaction/Activate Value");
        pose.Initialise(); // bakes the placement into the prefab so it looks right in the editor

        string path = $"Assets/Prefabs/Rig/{side} Virtual Hand.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void CreateRoomSceneIfMissing(string sceneName, string rootName)
    {
        string path = $"{ScenesDir}/{sceneName}.unity";
        if (File.Exists(path)) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject($"{rootName}_Root");
        new GameObject("Environment").transform.SetParent(root.transform);
        new GameObject("Props").transform.SetParent(root.transform);
        new GameObject("Lighting").transform.SetParent(root.transform);
        new GameObject("Patients").transform.SetParent(root.transform);
        EditorSceneManager.SaveScene(scene, path);
    }

    static void BuildPersistentScene(GameObject leftHand, GameObject rightHand)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Systems
        var systems = new GameObject("Systems");
        new GameObject("XR Interaction Manager", typeof(XRInteractionManager)).transform.SetParent(systems.transform);
        new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule)).transform.SetParent(systems.transform);
        var loader = new GameObject("Scene Loader", typeof(ERSceneLoader));
        loader.transform.SetParent(systems.transform);

        var rig = CreateRigAndSimulator(leftHand, rightHand);
        PlaceAtStart(rig);
        // DevSandbox was only for testing before the Triage Bay existed; the rooms provide the floor now.

        // Week 2-3 systems (feedback service, pause menu), if they have been built.
        AyeshaBuilder.AddSessionSystems(rig, systems.transform);

        Directory.CreateDirectory(ScenesDir);
        EditorSceneManager.SaveScene(scene, $"{ScenesDir}/ER_Persistent.unity");
    }

    /// <summary>XR rig with virtual hands and snap turn, plus the editor-only device simulator.</summary>
    internal static GameObject CreateRigAndSimulator(GameObject leftHand = null, GameObject rightHand = null)
    {
        if (leftHand == null) leftHand = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Rig/Left Virtual Hand.prefab");
        if (rightHand == null) rightHand = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Rig/Right Virtual Hand.prefab");

        var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigOriginPrefab));
        rig.transform.position = Vector3.zero;
        AttachHand(rig, "Left Controller", leftHand);
        AttachHand(rig, "Right Controller", rightHand);
        ConfigureRig(rig);

        // Device simulator (editor only; stripped from builds by the EditorOnly tag)
        var sim = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab));
        sim.tag = "EditorOnly";
        return rig;
    }

    static void AttachHand(GameObject rig, string controllerName, GameObject handPrefab)
    {
        var controller = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == controllerName);
        if (controller == null) { Debug.LogError($"[ERSceneBuilder] {controllerName} not found in rig"); return; }

        // Hide the stock controller model; the virtual hand replaces it.
        foreach (var t in controller.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("XR Controller ") || t.name == "UniversalController")
                t.gameObject.SetActive(false);

        var hand = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, controller);
        hand.transform.localPosition = Vector3.zero;
        hand.transform.localRotation = Quaternion.identity;
    }

    /// <summary>
    /// Where the user starts in the Triage Bay: by the door, with the practice block straight ahead (a little to
    /// the right) and patient P1 in the bed beside it.
    /// </summary>
    internal static void PlaceAtStart(GameObject rig)
    {
        rig.transform.SetPositionAndRotation(new Vector3(0.45f, 0f, 0.55f), Quaternion.Euler(0f, -100f, 0f));
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig.transform);
    }

    /// <summary>Comfort settings of the rig. Also applied in place to the saved ER_Persistent (Ayesha > 6).</summary>
    internal static void ConfigureRig(GameObject rig)
    {
        ConfigureTurning(rig);

        // Same values as ComfortRig keeps at runtime: the view starts 1.6 m above the floor whether the user sits or
        // stands. After changing between sitting and standing, recentre the headset.
        var origin = rig.GetComponent<XROrigin>();
        if (origin == null) { Debug.LogError("[ERSceneBuilder] No XROrigin on the rig"); return; }
        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
        origin.CameraYOffset = 1.6f;
        EditorUtility.SetDirty(origin);
        PrefabUtility.RecordPrefabInstancePropertyModifications(origin);
    }

    static void ConfigureTurning(GameObject rig)
    {
        // Snap turn in 15 degree steps on the thumbstick, no 180 turn-around.
        foreach (var snap in rig.GetComponentsInChildren<SnapTurnProvider>(true))
        {
            snap.turnAmount = 15f;
            snap.enableTurnAround = false;
            EditorUtility.SetDirty(snap);
            PrefabUtility.RecordPrefabInstancePropertyModifications(snap);
        }
        // Make sure the starter rig uses snap turn rather than smooth turn.
        foreach (var mb in rig.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || mb.GetType().Name != "ControllerInputActionManager") continue;
            var so = new SerializedObject(mb);
            var p = so.FindProperty("m_SmoothTurnEnabled");
            if (p != null) { p.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }

    static void BuildDevSandbox()
    {
        // Temporary test area so the rig can be tried before the rooms are blocked out.
        // Delete it once ER_TriageBay has a floor.
        var sandbox = new GameObject("DevSandbox (delete after room blockout)");
        var lightGo = new GameObject("Sandbox Light", typeof(Light));
        lightGo.transform.SetParent(sandbox.transform);
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        var light = lightGo.GetComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.None;

        var grey = CreateMaterial("Assets/Materials/Dev/DevGrey.mat", new Color(0.55f, 0.57f, 0.6f), 0.2f);
        var blue = CreateMaterial("Assets/Materials/Dev/DevBlue.mat", new Color(0.25f, 0.45f, 0.85f), 0.4f);
        var orange = CreateMaterial("Assets/Materials/Dev/DevOrange.mat", new Color(0.95f, 0.55f, 0.2f), 0.4f);

        var floor = Box("Floor", sandbox.transform, new Vector3(0, -0.05f, 0), new Vector3(6, 0.1f, 6), grey);
        floor.isStatic = true;
        var table = Box("Table (0.8 m)", sandbox.transform, new Vector3(0, 0.4f, 0.6f), new Vector3(1.2f, 0.8f, 0.6f), grey);
        table.isStatic = true;

        Grabbable("Test Cube", sandbox.transform, new Vector3(-0.2f, 0.85f, 0.5f), Vector3.one * 0.08f, blue);
        Grabbable("Test Cube Tall", sandbox.transform, new Vector3(0.2f, 0.88f, 0.5f), new Vector3(0.04f, 0.15f, 0.04f), orange);
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static void Grabbable(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var go = Box(name, parent, pos, size, mat);
        go.AddComponent<Rigidbody>();
        var grab = go.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;
        go.AddComponent<ActivateColorToggle>();
    }

    static void SetBuildScenes()
    {
        var names = new[] { "ER_Persistent" }.Concat(RoomScenes.Select(r => r.name));
        EditorBuildSettings.scenes = names
            .Select(n => new EditorBuildSettingsScene($"{ScenesDir}/{n}.unity", true)).ToArray();
    }

    // Quick sanity check of the hand placement, logged for review.
    [MenuItem("Tools/ER Responder/Log Hand Calibration")]
    public static void LogHandCalibration()
    {
        foreach (var side in new[] { "Left", "Right" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Rig/{side} Virtual Hand.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var pose = go.GetComponent<ControllerHandPose>();
            pose.Initialise();
            string p = side == "Left" ? "L_" : "R_";
            var all = go.GetComponentsInChildren<Transform>(true);
            Vector3 L(string n) => go.transform.InverseTransformPoint(all.First(t => t.name == p + n).position);
            Debug.Log($"[HandCal] {side}: wrist {L("Wrist"):F3} indexTip {L("IndexTip"):F3} middleTip {L("MiddleTip"):F3} " +
                      $"thumbTip {L("ThumbTip"):F3} palm {L("Palm"):F3}");
            Object.DestroyImmediate(go);
        }
    }
}
