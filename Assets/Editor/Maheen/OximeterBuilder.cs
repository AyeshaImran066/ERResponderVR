// Builds Maheen's pulse oximeter prefab and her private test scene, Test_Maheen.
// Re-running it overwrites Assets/Prefabs/Instruments/Oximeter, Assets/Materials/Oximeter and
// Assets/Scenes/Test/Test_Maheen.unity and nothing else, so it never touches another owner's work.
// Menu: Tools > ER Responder > Maheen > ...
using System.IO;
using System.Linq;
using System.Text;
using ERResponder.Instruments;
using ERResponder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class OximeterBuilder
{
    const string XRI = "Assets/Samples/XR Interaction Toolkit/3.3.2";
    const string RigOriginPrefab = XRI + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    const string SimulatorPrefab = XRI + "/XR Device Simulator/XR Device Simulator.prefab";

    const string PrefabDir = "Assets/Prefabs/Instruments/Oximeter";
    public const string PrefabPath = PrefabDir + "/PulseOximeter.prefab";
    const string MaterialDir = "Assets/Materials/Oximeter";
    const string TestScenePath = "Assets/Scenes/Test/Test_Maheen.unity";
    const string BedsideBoxPrefab = "Assets/UI/BedsideUIBox.prefab"; // Musab's, used as-is
    const string AudioDir = "Assets/Audio/Instruments";              // Musab's, used as-is

    const int TriangleBudget = 2000;
    const float UIScale = 0.0005f; // project rule: world-space UI at 0.0005 m per canvas unit

    // ---------------------------------------------------------------- menu

    [MenuItem("Tools/ER Responder/Maheen/1. Build Oximeter Prefab")]
    static void BuildPrefabMenu() => BuildPrefab();

    [MenuItem("Tools/ER Responder/Maheen/2. Build Test Scene")]
    public static void BuildTestScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var prefab = BuildPrefab();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildSystems();
        BuildRig(new Vector3(0.62f, 0f, 1.25f), 198f);
        BuildRoom();

        // Two patients with different readings, to show the oximeter reads whichever patient it is on.
        var p1 = BuildBed("Patient 1", new Vector3(0f, 0f, 0f), spo2: 91, pulse: 118);
        var p2 = BuildBed("Patient 2", new Vector3(-1.4f, 0f, 0f), spo2: 98, pulse: 72);
        AddBedsideBox(p1, "Patient 1", new Vector3(-0.10f, 1.30f, -0.20f));
        AddBedsideBox(p2, "Patient 2", new Vector3(-1.50f, 1.30f, -0.20f));

        BuildTrolley(prefab);

        Directory.CreateDirectory(Path.GetDirectoryName(TestScenePath));
        EditorSceneManager.SaveScene(scene, TestScenePath);
        Debug.Log($"[OximeterBuilder] Saved {TestScenePath}. Press Play and use the XR Device Simulator.");
    }

    [MenuItem("Tools/ER Responder/Maheen/3. Check Oximeter Prefab")]
    public static void CheckPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var report = new StringBuilder();
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "PASS  " : "FAIL  ") + what);
            if (!ok) failures++;
        }

        Check(prefab != null, $"Prefab exists at {PrefabPath}");
        if (prefab != null)
        {
            var instrument = prefab.GetComponent<Instrument>();
            var oxi = prefab.GetComponent<PulseOximeter>();
            int tris = CountTriangles(prefab);
            Check(instrument != null && instrument.kind == InstrumentKind.PulseOximeter, "Instrument kind is PulseOximeter");
            Check(prefab.GetComponent<XRGrabInteractable>() != null, "Has XRGrabInteractable on the root");
            Check(prefab.GetComponent<Rigidbody>() != null && prefab.GetComponent<Collider>() != null, "Has Rigidbody and collider");
            Check(oxi != null && oxi.spo2Text != null && oxi.pulseText != null && oxi.pulseMarker != null, "Screen texts and pulse marker are wired");
            Check(prefab.GetComponent<IBedsideReadingProvider>() != null, "Feeds the bedside box (IBedsideReadingProvider)");
            Check(tris < TriangleBudget, $"Triangles {tris} < {TriangleBudget}");
            Check(prefab.GetComponentsInChildren<Renderer>(true).All(r => r.shadowCastingMode == ShadowCastingMode.Off),
                  "No renderer casts shadows");
            Check(prefab.GetComponentsInChildren<Image>(true).All(i => Mathf.Approximately(i.color.a, 1f)), "Screen UI is opaque");
            var canvas = prefab.GetComponentInChildren<Canvas>(true);
            Check(canvas != null && canvas.renderMode == RenderMode.WorldSpace &&
                  Mathf.Approximately(canvas.transform.localScale.x, UIScale), "World-space canvas at 0.0005 scale");
        }

        report.Insert(0, $"Oximeter check: {(failures == 0 ? "ALL PASS" : failures + " FAILED")}\n");
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/MaheenOximeterCheck.txt", report.ToString());
        if (failures == 0) Debug.Log("[OximeterBuilder] " + report);
        else Debug.LogError("[OximeterBuilder] " + report);
    }

    [MenuItem("Tools/ER Responder/Maheen/4. Build Everything")]
    static void BuildAll()
    {
        BuildTestScene();
        CheckPrefab();
    }

    // ---------------------------------------------------------------- prefab

    public static GameObject BuildPrefab()
    {
        Directory.CreateDirectory(PrefabDir);
        var shell = Mat(MaterialDir, "OximeterShellWhite", new Color(0.92f, 0.93f, 0.94f), 0.40f);
        var clip = Mat(MaterialDir, "OximeterClipBlue", new Color(0.16f, 0.42f, 0.70f), 0.45f);
        var pad = Mat(MaterialDir, "OximeterPadGrey", new Color(0.22f, 0.23f, 0.25f), 0.15f);

        // Fingertip clip, about 6 cm long. The finger slides in along +Z (the same way the
        // finger socket on the patient points), so the clip snaps on lined up with the finger.
        var root = new GameObject("PulseOximeter");
        Shape(PrimitiveType.Cube, "LowerShell", root.transform, new Vector3(0f, -0.011f, 0f), new Vector3(0.036f, 0.012f, 0.056f), shell);
        Shape(PrimitiveType.Cube, "UpperShell", root.transform, new Vector3(0f, 0.011f, 0f), new Vector3(0.036f, 0.016f, 0.056f), clip);
        Shape(PrimitiveType.Cube, "FingerPad", root.transform, new Vector3(0f, 0f, 0.002f), new Vector3(0.026f, 0.010f, 0.054f), pad);
        Shape(PrimitiveType.Cylinder, "Hinge", root.transform, new Vector3(0f, 0f, -0.029f), new Vector3(0.012f, 0.019f, 0.012f), pad)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        var oxi = BuildScreen(root.transform);

        var box = root.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.038f, 0.040f, 0.060f);
        root.AddComponent<Rigidbody>().mass = 0.06f;
        var grab = root.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;
        grab.useDynamicAttach = true;
        var instrument = root.AddComponent<Instrument>();
        instrument.kind = InstrumentKind.PulseOximeter;
        SetDisplayName(instrument, "Pulse oximeter");

        var reader = root.AddComponent<PulseOximeter>();
        reader.spo2Text = oxi.spo2;
        reader.pulseText = oxi.pulse;
        reader.pulseMarker = oxi.marker;

        int tris = CountTriangles(root);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[OximeterBuilder] Saved {PrefabPath} ({tris} triangles, budget {TriangleBudget})");
        return prefab;
    }

    static (Text spo2, Text pulse, Image marker) BuildScreen(Transform parent)
    {
        // 60 x 80 canvas units = 3 cm x 4 cm, lying on the top face, readable from above.
        var go = new GameObject("Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f; // small text, keep it sharp
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(60f, 80f);
        rt.localScale = Vector3.one * UIScale;
        rt.localPosition = new Vector3(0f, 0.0192f, 0.003f);
        rt.localRotation = Quaternion.Euler(90f, 0f, 180f); // faces up; reads the right way round from the foot of the bed

        var dim = new Color(0.55f, 0.66f, 0.72f);
        Panel("Background", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.05f, 1f));

        // Top half: SpO2
        Label("SpO2Caption", rt, "SpO2 %", 10, FontStyle.Bold, dim, TextAnchor.UpperLeft,
              new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(4f, 26f), new Vector2(-2f, -2f));
        var spo2 = Label("SpO2Value", rt, "--", 28, FontStyle.Bold, dim, TextAnchor.LowerRight,
              new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(2f, 0f), new Vector2(-4f, -10f));

        // Bottom half: pulse rate, with the beat marker
        Label("PulseCaption", rt, "PR bpm", 10, FontStyle.Bold, dim, TextAnchor.UpperLeft,
              new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(4f, 26f), new Vector2(-2f, -2f));
        var pulse = Label("PulseValue", rt, "--", 22, FontStyle.Bold, dim, TextAnchor.LowerRight,
              new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(14f, 2f), new Vector2(-4f, -12f));
        var marker = Panel("PulseMarker", rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 6f), new Vector2(11f, 13f),
              new Color(0.95f, 0.25f, 0.25f, 1f)).GetComponent<Image>();
        marker.enabled = false;
        return (spo2, pulse, marker);
    }

    static void SetDisplayName(Instrument instrument, string name)
    {
        var so = new SerializedObject(instrument);
        var p = so.FindProperty("m_DisplayName");
        if (p != null) { p.stringValue = name; so.ApplyModifiedPropertiesWithoutUndo(); }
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
        if (rigPrefab == null) { Debug.LogError($"[OximeterBuilder] Rig prefab missing: {RigOriginPrefab}"); return; }
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
        rig.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        AttachHand(rig, "Left Controller", "Assets/Prefabs/Rig/Left Virtual Hand.prefab");
        AttachHand(rig, "Right Controller", "Assets/Prefabs/Rig/Right Virtual Hand.prefab");

        var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
        if (simPrefab != null) ((GameObject)PrefabUtility.InstantiatePrefab(simPrefab)).tag = "EditorOnly";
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

    static string TestMatDir => "Assets/Materials/Maheen";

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

        var floor = Shape(PrimitiveType.Cube, "Floor", room.transform, new Vector3(-0.7f, -0.05f, 0f), new Vector3(7f, 0.1f, 6f),
                          Mat(TestMatDir, "MaheenTestFloor", new Color(0.55f, 0.57f, 0.60f), 0.15f), true);
        GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
    }

    /// <summary>Bed with a patient whose right index finger has the fingertip socket. Returns the patient root.</summary>
    static GameObject BuildBed(string patientName, Vector3 origin, int spo2, int pulse)
    {
        var skin = Mat(TestMatDir, "MaheenTestSkin", new Color(0.78f, 0.60f, 0.48f), 0.25f);
        var linen = Mat(TestMatDir, "MaheenTestLinen", new Color(0.85f, 0.87f, 0.90f), 0.10f);
        var frame = Mat(TestMatDir, "MaheenTestBedFrame", new Color(0.35f, 0.37f, 0.40f), 0.45f);

        var bed = new GameObject($"Bed ({patientName})");
        bed.transform.position = origin;
        Shape(PrimitiveType.Cube, "Frame", bed.transform, new Vector3(0f, 0.30f, 0f), new Vector3(0.90f, 0.56f, 2.00f), frame, true);
        Shape(PrimitiveType.Cube, "Mattress", bed.transform, new Vector3(0f, 0.60f, 0f), new Vector3(0.88f, 0.10f, 1.98f), linen, true);

        var patient = new GameObject(patientName);
        patient.transform.position = origin;
        Shape(PrimitiveType.Cube, "Torso", patient.transform, new Vector3(0f, 0.75f, -0.15f), new Vector3(0.44f, 0.22f, 0.74f), linen);
        Shape(PrimitiveType.Sphere, "Head", patient.transform, new Vector3(0f, 0.74f, -0.70f), new Vector3(0.19f, 0.22f, 0.21f), skin);
        Shape(PrimitiveType.Cylinder, "RightArm", patient.transform, new Vector3(0.30f, 0.70f, 0.04f), new Vector3(0.085f, 0.28f, 0.085f), skin)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Shape(PrimitiveType.Sphere, "RightHand", patient.transform, new Vector3(0.30f, 0.70f, 0.37f), new Vector3(0.09f, 0.055f, 0.12f), skin);
        Shape(PrimitiveType.Cylinder, "IndexFinger", patient.transform, new Vector3(0.30f, 0.70f, 0.455f), new Vector3(0.018f, 0.032f, 0.018f), skin)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        var oxData = patient.AddComponent<PatientOximetry>();
        oxData.spo2Percent = spo2;
        oxData.pulseBpm = pulse;

        // Fingertip socket, same position and size as the one in Test_Musab.
        var go = new GameObject("Socket_Fingertip");
        go.transform.SetParent(patient.transform, false);
        go.transform.localPosition = new Vector3(0.30f, 0.70f, 0.485f);
        var trigger = go.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.038f;
        var socket = go.AddComponent<InstrumentSocket>();
        socket.accepts = InstrumentKind.PulseOximeter;
        socket.site = BodySite.Fingertip;
        socket.requireReleaseBeforeSnap = true;
        AddIndicator(go);
        return patient;
    }

    static void AddIndicator(GameObject socketGo)
    {
        var markerMat = Mat(TestMatDir, "MaheenSocketMarker", new Color(0.62f, 0.64f, 0.67f), 0.2f);
        var marker = Shape(PrimitiveType.Sphere, "Marker", socketGo.transform, Vector3.zero, Vector3.one * 0.022f, markerMat);
        var indicator = socketGo.AddComponent<SocketIndicator>();
        indicator.marker = marker.GetComponent<Renderer>();
        var audio = socketGo.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.maxDistance = 6f;
        indicator.audioSource = audio;
        indicator.snapClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/Snap.wav");
        indicator.wrongClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/WrongBuzz.wav");
    }

    static void AddBedsideBox(GameObject patient, string patientName, Vector3 position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BedsideBoxPrefab);
        if (prefab == null) { Debug.LogWarning($"[OximeterBuilder] {BedsideBoxPrefab} not found; skipping the bedside box."); return; }
        var box = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        box.name = $"BedsideUIBox ({patientName})";
        box.transform.position = position;
        var binder = box.AddComponent<BedsideUIBinder>();
        binder.box = box.GetComponent<BedsideUIBox>();
        binder.patientRoot = patient.transform;
        binder.patientName = patientName;
    }

    static void BuildTrolley(GameObject oximeterPrefab)
    {
        var steel = Mat(TestMatDir, "MaheenTestTrolley", new Color(0.62f, 0.64f, 0.67f), 0.60f);
        var amber = Mat(TestMatDir, "MaheenTestAmber", new Color(0.92f, 0.62f, 0.18f), 0.35f);

        var trolley = new GameObject("Trolley");
        Shape(PrimitiveType.Cube, "Top", trolley.transform, new Vector3(0.86f, 0.74f, 0.20f), new Vector3(0.52f, 0.04f, 0.42f), steel, true);
        Shape(PrimitiveType.Cube, "Leg", trolley.transform, new Vector3(0.86f, 0.36f, 0.20f), new Vector3(0.08f, 0.72f, 0.08f), steel, true);
        Shape(PrimitiveType.Cube, "Base", trolley.transform, new Vector3(0.86f, 0.03f, 0.20f), new Vector3(0.40f, 0.06f, 0.34f), steel, true);

        if (oximeterPrefab != null)
        {
            var oxi = (GameObject)PrefabUtility.InstantiatePrefab(oximeterPrefab);
            oxi.transform.position = new Vector3(0.95f, 0.785f, 0.12f);
        }

        // Wrong kind on purpose, to check the fingertip socket refuses anything but the oximeter.
        var wrong = new GameObject("Placeholder Penlight (wrong kind on purpose)");
        wrong.transform.position = new Vector3(0.72f, 0.775f, 0.12f);
        var size = new Vector3(0.016f, 0.016f, 0.11f);
        Shape(PrimitiveType.Cube, "Body", wrong.transform, Vector3.zero, size, amber);
        wrong.AddComponent<BoxCollider>().size = size;
        wrong.AddComponent<Rigidbody>().mass = 0.05f;
        var grab = wrong.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;
        grab.useDynamicAttach = true;
        wrong.AddComponent<Instrument>().kind = InstrumentKind.Penlight;
    }

    // ---------------------------------------------------------------- helpers

    static Material Mat(string dir, string name, Color color, float smoothness)
    {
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

    /// <summary>Primitive with no collider unless <paramref name="solid"/> is set, and no shadows.</summary>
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

    static GameObject Panel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        Place(go, parent, anchorMin, anchorMax, offsetMin, offsetMax);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return go;
    }

    static Text Label(string name, Transform parent, string text, int size, FontStyle style, Color color, TextAnchor anchor,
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
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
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

    static int CountTriangles(GameObject root)
    {
        int total = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) total += mf.sharedMesh.triangles.Length / 3;
        return total;
    }
}
