// Builds Musab's blood-pressure machine prefab and his private test scene.
// Re-running it overwrites Assets/Prefabs/Instruments/BPMachine and Assets/Scenes/Test/Test_Musab.unity
// and nothing else, so it never touches another owner's scene.
// Menu: Tools > ER Responder > Musab > ...
using System.IO;
using System.Linq;
using ERResponder.Instruments;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class BPMachineBuilder
{
    const string XRI = "Assets/Samples/XR Interaction Toolkit/3.3.2";
    const string RigOriginPrefab = XRI + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    const string SimulatorPrefab = XRI + "/XR Device Simulator/XR Device Simulator.prefab";

    const string PrefabDir = "Assets/Prefabs/Instruments/BPMachine";
    const string PrefabPath = PrefabDir + "/BPMachine.prefab";
    const string TestScenePath = "Assets/Scenes/Test/Test_Musab.unity";

    // ---------------------------------------------------------------- menu

    [MenuItem("Tools/ER Responder/Musab/1. Build BP Machine Prefab")]
    public static void BuildPrefab()
    {
        Directory.CreateDirectory(PrefabDir);
        var root = CreateBPMachine();
        RunPrefabSteps(root);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        int tris = CountTriangles(root);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[BPMachineBuilder] Saved {PrefabPath} ({tris} triangles, budget 2000)");
        if (tris > 2000) Debug.LogWarning($"[BPMachineBuilder] Over the 2,000 triangle budget: {tris}");
        Selection.activeObject = prefab;
    }

    [MenuItem("Tools/ER Responder/Musab/2. Build Test Scene")]
    public static void BuildTestScene()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) BuildPrefab();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        BuildSystems();
        BuildRig(new Vector3(0.62f, 0f, 1.25f), 198f);
        BuildRoom();
        var sockets = BuildPatient();
        BuildTrolleyAndInstruments();
        RunSceneSteps();

        Directory.CreateDirectory(Path.GetDirectoryName(TestScenePath));
        EditorSceneManager.SaveScene(scene, TestScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[BPMachineBuilder] Saved {TestScenePath} with {sockets} instrument sockets. " +
                  "Press Play and use the XR Device Simulator.");
    }

    [MenuItem("Tools/ER Responder/Musab/3. Build Everything")]
    public static void BuildAll()
    {
        BuildPrefab();
        BuildTestScene();
    }

    /// <summary>
    /// Lets later features (feedback, bedside UI, stethoscope, tutorial) add themselves to
    /// Test_Musab without this file knowing about them: any static editor method marked
    /// [MusabTestSceneStep] runs here, lowest order first.
    /// </summary>
    static void RunSceneSteps()
    {
        var steps = TypeCache.GetMethodsWithAttribute<MusabTestSceneStepAttribute>()
            .Where(m => m.IsStatic && m.GetParameters().Length == 0)
            .OrderBy(m => ((MusabTestSceneStepAttribute)m.GetCustomAttributes(typeof(MusabTestSceneStepAttribute), false)[0]).order);
        foreach (var step in steps) step.Invoke(null, null);
    }

    /// <summary>Same idea for the prefab: static editor methods marked [MusabBPMachineStep] receive the BP machine root before it is saved.</summary>
    static void RunPrefabSteps(GameObject root)
    {
        var steps = TypeCache.GetMethodsWithAttribute<MusabBPMachineStepAttribute>()
            .Where(m => m.IsStatic && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(GameObject));
        foreach (var step in steps) step.Invoke(null, new object[] { root });
    }

    // ---------------------------------------------------------------- BP machine

    /// <summary>
    /// Aneroid sphygmomanometer: a cuff that snaps onto the upper arm with the gauge mounted
    /// on it, and a separate bulb joined to the gauge by a tube that follows both ends.
    /// Shapes are generated low-poly meshes (MusabMeshGen), well under the 2,000 triangle budget.
    /// </summary>
    static GameObject CreateBPMachine()
    {
        var navy = Mat("BPCuffNavy", new Color(0.13f, 0.20f, 0.38f), 0.25f);
        var piping = Mat("BPCuffPiping", new Color(0.07f, 0.10f, 0.20f), 0.30f);
        var velcro = Mat("BPCuffVelcro", new Color(0.55f, 0.57f, 0.60f), 0.05f);
        var black = Mat("BPBulbBlack", new Color(0.08f, 0.08f, 0.09f), 0.35f);
        var chrome = MusabMeshGen.Metal("BPGaugeBezel", new Color(0.78f, 0.80f, 0.83f), 0.85f, 0.9f);
        var red = Mat("BPNeedleRed", new Color(0.80f, 0.12f, 0.12f), 0.30f);
        var tubeMat = Mat("BPTubeGrey", new Color(0.16f, 0.16f, 0.18f), 0.40f);
        const float zeroAngle = 0f, sweepAngle = -320f, maxMmHg = 300f;   // must match BPMachine's defaults
        var dialTex = MusabMeshGen.DialTexture("BPDial", zeroAngle, sweepAngle, maxMmHg);
        var face = MusabMeshGen.Textured("BPGaugeFace", dialTex, 0.25f);

        var root = new GameObject("BPMachine");
        var flipFront = Quaternion.Euler(-90f, 0f, 0f);   // lathe +Y -> dial front (-Z)
        var alongArm = Quaternion.Euler(0f, 0f, 90f);     // lathe +Y -> along the arm (X)

        // --- cuff: a padded band open along X so it slips over the limb, with stitched edges and a velcro strip
        var cuff = new GameObject("Cuff");
        cuff.transform.SetParent(root.transform);
        var bandMesh = MusabMeshGen.Lathe("BPCuffBand", new[] { new Vector2(0.053f, -0.07f), new Vector2(0.059f, -0.07f), new Vector2(0.0595f, -0.066f), new Vector2(0.0595f, 0.066f), new Vector2(0.059f, 0.07f), new Vector2(0.053f, 0.07f), new Vector2(0.053f, -0.07f) }, 20);
        MusabMeshGen.Part("CuffBand", cuff.transform, bandMesh, navy, Vector3.zero, alongArm);
        var edgeMesh = MusabMeshGen.Lathe("BPCuffEdge", new[] { new Vector2(0.0601f, -0.003f), new Vector2(0.0611f, -0.002f), new Vector2(0.0611f, 0.002f), new Vector2(0.0601f, 0.003f) }, 16);
        MusabMeshGen.Part("EdgeA", cuff.transform, edgeMesh, piping, new Vector3(-0.0655f, 0f, 0f), alongArm);
        MusabMeshGen.Part("EdgeB", cuff.transform, edgeMesh, piping, new Vector3(0.0655f, 0f, 0f), alongArm);
        var velcroMesh = MusabMeshGen.Lathe("BPCuffVelcro", new[] { new Vector2(0.0594f, -0.052f), new Vector2(0.0601f, -0.052f), new Vector2(0.0601f, 0.052f), new Vector2(0.0594f, 0.052f) }, 6, 140f, 230f);
        MusabMeshGen.Part("Velcro", cuff.transform, velcroMesh, velcro, Vector3.zero, alongArm);

        var cuffBody = cuff.AddComponent<Rigidbody>();
        cuffBody.mass = 0.25f;
        var cuffCollider = cuff.AddComponent<BoxCollider>();
        cuffCollider.size = new Vector3(0.145f, 0.125f, 0.125f);
        MakeGrabbable(cuff);
        var cuffInstrument = cuff.AddComponent<Instrument>();
        cuffInstrument.kind = InstrumentKind.BloodPressureCuff;

        // --- gauge, mounted on the cuff so it stays readable once the cuff is on the arm
        var stemMesh = MusabMeshGen.Lathe("BPGaugeStem", new[] { new Vector2(0f, 0f), new Vector2(0.006f, 0f), new Vector2(0.0045f, 0.004f), new Vector2(0.0045f, 0.024f), new Vector2(0f, 0.024f) }, 8);

        var gauge = new GameObject("Gauge");
        gauge.transform.SetParent(cuff.transform);
        gauge.transform.localPosition = new Vector3(0f, 0.085f, 0f);
        gauge.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f); // tilted toward the user

        var bezelMesh = MusabMeshGen.Lathe("BPGaugeBezel", new[] { new Vector2(0f, 0f), new Vector2(0.031f, 0f), new Vector2(0.034f, 0.003f), new Vector2(0.034f, 0.011f), new Vector2(0.0315f, 0.0135f), new Vector2(0.0293f, 0.0105f), new Vector2(0.0293f, 0.007f), new Vector2(0f, 0.007f) }, 24);
        MusabMeshGen.Part("Bezel", gauge.transform, bezelMesh, chrome, Vector3.zero, flipFront);
        // Mounting post behind the face (+Z), running down into the cuff.
        MusabMeshGen.Part("GaugeStem", gauge.transform, stemMesh, chrome, new Vector3(0f, -0.02f, 0.006f), Quaternion.Euler(180f, 0f, 0f));
        MusabMeshGen.Part("Dial", gauge.transform, MusabMeshGen.Disc("BPGaugeDial", 0.0293f, 28), face, new Vector3(0f, 0f, -0.0075f), Quaternion.identity);

        // Needle pivots about its local Z, which is the dial's axis; it points along +Y at 0 mmHg.
        var pivot = new GameObject("NeedlePivot");
        pivot.transform.SetParent(gauge.transform);
        pivot.transform.localPosition = new Vector3(0f, 0f, -0.0085f);
        pivot.transform.localRotation = Quaternion.identity;
        Shape(PrimitiveType.Cube, "NeedleBody", pivot.transform,
            new Vector3(0f, 0.0105f, 0f), new Vector3(0.0022f, 0.0245f, 0.0008f), red);
        Shape(PrimitiveType.Cube, "NeedleTail", pivot.transform,
            new Vector3(0f, -0.004f, 0f), new Vector3(0.0035f, 0.007f, 0.0008f), red);
        var hubMesh = MusabMeshGen.Lathe("BPGaugeHub", new[] { new Vector2(0f, 0f), new Vector2(0.0035f, 0f), new Vector2(0.0035f, 0.0012f), new Vector2(0.002f, 0.0022f), new Vector2(0f, 0.0025f) }, 10);
        MusabMeshGen.Part("NeedleHub", gauge.transform, hubMesh, chrome, new Vector3(0f, 0f, -0.0089f), flipFront);

        var cuffPort = new GameObject("TubePort");
        cuffPort.transform.SetParent(cuff.transform);
        cuffPort.transform.localPosition = new Vector3(0f, -0.055f, 0.03f);

        // --- bulb, held in the free hand: an egg of rubber with a metal release valve on top
        var bulb = new GameObject("Bulb");
        bulb.transform.SetParent(root.transform);
        bulb.transform.localPosition = new Vector3(0.18f, -0.10f, 0f);
        var bulbMesh = MusabMeshGen.Lathe("BPBulb", new[] { new Vector2(0f, -0.033f), new Vector2(0.01f, -0.0315f), new Vector2(0.0175f, -0.0265f), new Vector2(0.0225f, -0.018f), new Vector2(0.0245f, -0.007f), new Vector2(0.0242f, 0.004f), new Vector2(0.0222f, 0.014f), new Vector2(0.018f, 0.022f), new Vector2(0.0125f, 0.0285f), new Vector2(0.0082f, 0.0325f), new Vector2(0.0078f, 0.036f), new Vector2(0f, 0.036f) }, 14);
        var bulbBody = MusabMeshGen.Part("BulbBody", bulb.transform, bulbMesh, black, Vector3.zero, Quaternion.identity);
        var valveMesh = MusabMeshGen.Lathe("BPValve", new[] { new Vector2(0f, 0f), new Vector2(0.0075f, 0f), new Vector2(0.0075f, 0.008f), new Vector2(0.0055f, 0.01f), new Vector2(0.0055f, 0.02f), new Vector2(0f, 0.02f) }, 10);
        MusabMeshGen.Part("Valve", bulb.transform, valveMesh, chrome, new Vector3(0f, 0.035f, 0f), Quaternion.identity);
        var screwMesh = MusabMeshGen.Lathe("BPValveScrew", new[] { new Vector2(0f, 0f), new Vector2(0.0058f, 0f), new Vector2(0.0058f, 0.005f), new Vector2(0f, 0.005f) }, 8);
        MusabMeshGen.Part("ValveScrew", bulb.transform, screwMesh, chrome, new Vector3(0.0055f, 0.040f, 0f), Quaternion.Euler(0f, 0f, -90f));

        var bulbRb = bulb.AddComponent<Rigidbody>();
        bulbRb.mass = 0.12f;
        var bulbCollider = bulb.AddComponent<SphereCollider>();
        bulbCollider.radius = 0.038f;
        MakeGrabbable(bulb);

        var bulbPort = new GameObject("TubePort");
        bulbPort.transform.SetParent(bulb.transform);
        bulbPort.transform.localPosition = new Vector3(0f, 0.055f, 0f);

        // --- tube between the two, redrawn every frame so it follows both ends
        var tube = new GameObject("Tube", typeof(LineRenderer));
        tube.transform.SetParent(root.transform);
        var line = tube.GetComponent<LineRenderer>();
        line.sharedMaterial = tubeMat;
        line.widthMultiplier = 0.007f;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.textureMode = LineTextureMode.Stretch;
        var link = tube.AddComponent<TubeLink>();
        link.from = cuffPort.transform;
        link.to = bulbPort.transform;

        // --- wiring
        var machine = root.AddComponent<BPMachine>();
        machine.cuff = cuffInstrument;
        machine.needle = pivot.transform;
        machine.bulbVisual = bulbBody.transform;

        var bulbPump = bulb.AddComponent<BPBulb>();
        bulbPump.machine = machine;

        var audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.maxDistance = 6f;

        return root;
    }

    // ---------------------------------------------------------------- test scene

    static void BuildSystems()
    {
        var systems = new GameObject("Systems");
        new GameObject("XR Interaction Manager", typeof(XRInteractionManager)).transform.SetParent(systems.transform);
        new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule)).transform.SetParent(systems.transform);
    }

    static void BuildRig(Vector3 position, float yaw)
    {
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigOriginPrefab);
        if (rigPrefab == null) { Debug.LogError($"[BPMachineBuilder] Rig prefab missing: {RigOriginPrefab}"); return; }

        var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
        rig.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        AttachHand(rig, "Left Controller", "Assets/Prefabs/Rig/Left Virtual Hand.prefab");
        AttachHand(rig, "Right Controller", "Assets/Prefabs/Rig/Right Virtual Hand.prefab");

        var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
        if (simPrefab != null)
        {
            var sim = (GameObject)PrefabUtility.InstantiatePrefab(simPrefab);
            sim.tag = "EditorOnly";
        }
    }

    static void AttachHand(GameObject rig, string controllerName, string handPrefabPath)
    {
        var controller = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == controllerName);
        var handPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(handPrefabPath);
        if (controller == null || handPrefab == null) return;

        foreach (var t in controller.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("XR Controller ") || t.name == "UniversalController")
                t.gameObject.SetActive(false);

        var hand = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, controller);
        hand.transform.localPosition = Vector3.zero;
        hand.transform.localRotation = Quaternion.identity;
    }

    static void BuildRoom()
    {
        var room = new GameObject("Room");

        var lightGo = new GameObject("Key Light", typeof(Light));
        lightGo.transform.SetParent(room.transform);
        lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        var light = lightGo.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.05f;
        light.shadows = LightShadows.None; // project rule: no real-time shadows

        var floorMat = Mat("TestFloorGrey", new Color(0.55f, 0.57f, 0.60f), 0.15f);
        var floor = Shape(PrimitiveType.Cube, "Floor", room.transform,
            new Vector3(0f, -0.05f, 0f), new Vector3(6f, 0.1f, 6f), floorMat, true);
        GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
    }

    /// <summary>Patient lying on the bed, with the three snap sockets. Returns how many sockets were made.</summary>
    static int BuildPatient()
    {
        var skin = Mat("TestSkin", new Color(0.78f, 0.60f, 0.48f), 0.25f);
        var linen = Mat("TestLinen", new Color(0.85f, 0.87f, 0.90f), 0.10f);
        var frame = Mat("TestBedFrame", new Color(0.35f, 0.37f, 0.40f), 0.45f);

        var bed = new GameObject("Bed");
        Shape(PrimitiveType.Cube, "Frame", bed.transform, new Vector3(0f, 0.30f, 0f), new Vector3(0.90f, 0.56f, 2.00f), frame, true);
        Shape(PrimitiveType.Cube, "Mattress", bed.transform, new Vector3(0f, 0.60f, 0f), new Vector3(0.88f, 0.10f, 1.98f), linen, true);

        var patient = new GameObject("Patient");
        Shape(PrimitiveType.Cube, "Torso", patient.transform, new Vector3(0f, 0.75f, -0.15f), new Vector3(0.44f, 0.22f, 0.74f), linen);
        Shape(PrimitiveType.Sphere, "Head", patient.transform, new Vector3(0f, 0.74f, -0.70f), new Vector3(0.19f, 0.22f, 0.21f), skin);

        // Right arm lying alongside the body, running along +Z toward the foot of the bed.
        var arm = Shape(PrimitiveType.Cylinder, "RightArm", patient.transform,
            new Vector3(0.30f, 0.70f, 0.04f), new Vector3(0.085f, 0.28f, 0.085f), skin);
        arm.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Shape(PrimitiveType.Sphere, "RightHand", patient.transform, new Vector3(0.30f, 0.70f, 0.37f), new Vector3(0.09f, 0.055f, 0.12f), skin);
        Shape(PrimitiveType.Cylinder, "IndexFinger", patient.transform, new Vector3(0.30f, 0.70f, 0.455f), new Vector3(0.018f, 0.032f, 0.018f), skin)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        int made = 0;
        made += Socket(patient.transform, "Socket_UpperArm", new Vector3(0.30f, 0.74f, -0.14f), 0.085f,
                       InstrumentKind.BloodPressureCuff, BodySite.UpperArm) ? 1 : 0;
        made += Socket(patient.transform, "Socket_Fingertip", new Vector3(0.30f, 0.70f, 0.485f), 0.038f,
                       InstrumentKind.PulseOximeter, BodySite.Fingertip) ? 1 : 0;
        made += Socket(patient.transform, "Socket_Chest", new Vector3(0f, 0.87f, -0.30f), 0.065f,
                       InstrumentKind.Stethoscope, BodySite.Chest) ? 1 : 0;
        return made;
    }

    static bool Socket(Transform parent, string name, Vector3 pos, float radius, InstrumentKind accepts, BodySite site)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.localPosition = pos;

        var trigger = go.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = radius;

        var socket = go.AddComponent<InstrumentSocket>();
        socket.accepts = accepts;
        socket.site = site;
        socket.requireReleaseBeforeSnap = true;
        return true;
    }

    static void BuildTrolleyAndInstruments()
    {
        var steel = Mat("TestTrolleySteel", new Color(0.62f, 0.64f, 0.67f), 0.60f);
        var white = Mat("TestPlasticWhite", new Color(0.90f, 0.91f, 0.92f), 0.35f);
        var amber = Mat("TestPlasticAmber", new Color(0.92f, 0.62f, 0.18f), 0.35f);

        var trolley = new GameObject("Trolley");
        Shape(PrimitiveType.Cube, "Top", trolley.transform, new Vector3(0.86f, 0.74f, 0.20f), new Vector3(0.52f, 0.04f, 0.42f), steel, true);
        Shape(PrimitiveType.Cube, "Leg", trolley.transform, new Vector3(0.86f, 0.36f, 0.20f), new Vector3(0.08f, 0.72f, 0.08f), steel, true);
        Shape(PrimitiveType.Cube, "Base", trolley.transform, new Vector3(0.86f, 0.03f, 0.20f), new Vector3(0.40f, 0.06f, 0.34f), steel, true);

        var bpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (bpPrefab != null)
        {
            var bp = (GameObject)PrefabUtility.InstantiatePrefab(bpPrefab);
            bp.transform.position = new Vector3(0.80f, 0.93f, 0.20f);
        }

        // Placeholder instruments: the oximeter belongs in the fingertip socket, the penlight in
        // none of them, so the sockets can be shown to accept only what they are set to.
        MakeTestInstrument("Placeholder Oximeter", InstrumentKind.PulseOximeter, white,
            new Vector3(1.00f, 0.79f, 0.08f), new Vector3(0.035f, 0.030f, 0.055f));
        MakeTestInstrument("Placeholder Penlight (wrong kind on purpose)", InstrumentKind.Penlight, amber,
            new Vector3(0.70f, 0.79f, 0.08f), new Vector3(0.016f, 0.016f, 0.11f));
    }

    static void MakeTestInstrument(string name, InstrumentKind kind, Material mat, Vector3 pos, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var body = Shape(PrimitiveType.Cube, "Body", go.transform, Vector3.zero, size, mat);
        body.transform.position = pos;
        Object.DestroyImmediate(body.GetComponent<Collider>());

        var box = go.AddComponent<BoxCollider>();
        box.size = size;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.1f;
        MakeGrabbable(go);
        go.AddComponent<Instrument>().kind = kind;
    }

    // ---------------------------------------------------------------- helpers

    static void MakeGrabbable(GameObject go)
    {
        var grab = go.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;
        grab.useDynamicAttach = true;
    }

    /// <summary>Primitive with no collider unless <paramref name="solid"/> is set (furniture and the floor are solid).</summary>
    static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool solid = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;

        var col = go.GetComponent<Collider>();
        if (col != null && !solid) Object.DestroyImmediate(col);

        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    static Material Mat(string name, Color color, float smoothness)
    {
        const string dir = "Assets/Materials/Instruments";
        Directory.CreateDirectory(dir);
        string path = $"{dir}/{name}.mat";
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

    static int CountTriangles(GameObject root)
    {
        int total = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) total += mf.sharedMesh.triangles.Length / 3;
        return total;
    }
}

/// <summary>Marks a static, parameterless editor method that adds content to Test_Musab when it is rebuilt.</summary>
[System.AttributeUsage(System.AttributeTargets.Method)]
public sealed class MusabTestSceneStepAttribute : System.Attribute
{
    public readonly int order;
    public MusabTestSceneStepAttribute(int order = 0) { this.order = order; }
}

/// <summary>Marks a static editor method taking the BP machine root GameObject; it runs before the prefab is saved.</summary>
[System.AttributeUsage(System.AttributeTargets.Method)]
public sealed class MusabBPMachineStepAttribute : System.Attribute { }
