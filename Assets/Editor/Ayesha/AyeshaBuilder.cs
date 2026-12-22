// Builds Ayesha's week 2-3 content: patient vitals profiles, the placeholder patient avatar with
// reactive eyes, the penlight, triage tags and rack, the feedback service and the pause menu.
// Adds the feedback service and pause menu to ER_Persistent, and builds Test_Ayesha to try it all.
// Safe to re-run: prefabs and Test_Ayesha are rebuilt, ER_Persistent only gets what is missing.
// Menu: Tools > ER Responder > Ayesha > Build All
using System.IO;
using System.Linq;
using ERResponder.Dev;
using ERResponder.Feedback;
using ERResponder.Instruments;
using ERResponder.Patients;
using ERResponder.Triage;
using ERResponder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static partial class AyeshaBuilder
{
    const string DataDir = "Assets/Data/Patients";
    const string MatDir = "Assets/Materials/Ayesha";
    const string FeedbackMatDir = "Assets/Materials/Feedback";
    const string PatientPrefab = "Assets/Prefabs/Patients/PatientAvatar.prefab";
    const string PenlightPrefab = "Assets/Prefabs/Instruments/Penlight/Penlight.prefab";
    const string TagDir = "Assets/Prefabs/Instruments/TriageTags";
    const string RackPrefab = TagDir + "/TriageTagRack.prefab";
    const string FeedbackPrefab = "Assets/Prefabs/Rig/FeedbackService.prefab";
    const string PausePrefab = "Assets/Prefabs/Rig/PauseMenu.prefab";
    const string TestScene = "Assets/Scenes/Test/Test_Ayesha.unity";
    const string PersistentScene = "Assets/Scenes/ER_Persistent.unity";
    const string AudioDir = "Assets/Audio/Instruments";
    const string InputActions = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/XRI Default Input Actions.inputactions";

    [MenuItem("Tools/ER Responder/Ayesha/Build All")]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildProfiles();
        BuildFeedbackPrefab();
        BuildPausePrefab();
        BuildPenlight();
        BuildTriageTags();
        BuildPatientAvatar();
        VisualUpgrade();               // detailed patient, penlight and tag models (in place)
        AddToPersistentScene();
        BuildTestScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[AyeshaBuilder] Build All done");
    }

    // ------------------------------------------------------------------ data

    [MenuItem("Tools/ER Responder/Ayesha/1. Patient Profiles")]
    public static void BuildProfiles()
    {
        Directory.CreateDirectory(DataDir);
        var heartNormal = Clip("HeartNormal.wav");
        var heartFast = Clip("HeartFast.wav");
        var lungsClear = Clip("LungsClear.wav");
        var lungsWheeze = Clip("LungsWheeze.wav");

        Profile("Patient_P1", "P1", "Patient 1", "Walking wounded: deep cut on the forearm, talking normally.",
            98, 84, 124, 82, PupilState.Reactive, heartNormal, "84 bpm, regular", lungsClear, "clear", TriageCategory.Green);
        Profile("Patient_P2", "P2", "Patient 2", "Head injury after a fall. Unresponsive, slow breathing.",
            91, 52, 172, 96, PupilState.FixedDilated, heartNormal, "52 bpm, slow", lungsClear, "shallow, irregular", TriageCategory.Red);
        Profile("Patient_P3", "P3", "Patient 3", "Struggling to breathe, wheezing, can't finish a sentence.",
            86, 122, 138, 88, PupilState.Reactive, heartFast, "122 bpm, fast", lungsWheeze, "wheeze both sides", TriageCategory.Red);
        Profile("Patient_P4", "P4", "Patient 4", "Suspected broken leg, alert, in a lot of pain.",
            96, 104, 112, 72, PupilState.Reactive, heartFast, "104 bpm, regular", lungsClear, "clear", TriageCategory.Yellow);
    }

    static void Profile(string file, string id, string name, string presentation, int spo2, int pulse, int sys, int dia,
        PupilState pupils, AudioClip heart, string heartNote, AudioClip lungs, string lungNote, TriageCategory expected)
    {
        string path = $"{DataDir}/{file}.asset";
        var p = AssetDatabase.LoadAssetAtPath<PatientVitalsProfile>(path);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<PatientVitalsProfile>();
            AssetDatabase.CreateAsset(p, path);
        }
        p.patientId = id; p.displayName = name; p.presentation = presentation;
        p.spo2Percent = spo2; p.pulseBpm = pulse; p.systolic = sys; p.diastolic = dia;
        p.pupils = pupils; p.heartClip = heart; p.heartNote = heartNote; p.lungClip = lungs; p.lungNote = lungNote;
        p.expectedTriage = expected;
        EditorUtility.SetDirty(p);
    }

    // ------------------------------------------------------------------ feedback + pause

    [MenuItem("Tools/ER Responder/Ayesha/2. Feedback Service and Pause Menu")]
    public static void BuildFeedbackAndPause()
    {
        BuildFeedbackPrefab();
        BuildPausePrefab();
    }

    static void BuildFeedbackPrefab()
    {
        Directory.CreateDirectory(FeedbackMatDir);
        var valid = OutlineMat("OutlineValid", new Color(0.20f, 0.85f, 0.30f));
        var wrong = OutlineMat("OutlineWrong", new Color(0.92f, 0.18f, 0.15f));

        var go = new GameObject("FeedbackService");
        var audio = AddAudio(go, spatial: true);
        var fs = go.AddComponent<FeedbackService>();
        fs.audioSource = audio;
        fs.correctClip = Clip("Snap.wav");
        fs.wrongClip = Clip("WrongBuzz.wav");
        fs.validOutlineMaterial = valid;
        fs.wrongOutlineMaterial = wrong;
        Save(go, FeedbackPrefab);
    }

    static Material OutlineMat(string name, Color c)
    {
        string path = $"{FeedbackMatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("ERResponder/Outline");
        if (shader == null) { Debug.LogError("[AyeshaBuilder] Outline shader not found"); return null; }
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetColor("_OutlineColor", c);
        m.SetFloat("_OutlineWidth", 0.003f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void BuildPausePrefab()
    {
        var root = new GameObject("PauseMenu");
        var pause = root.AddComponent<PauseMenu>();

        var action = new InputAction("Pause Menu", InputActionType.Button);
        action.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        action.AddBinding("<XRController>{LeftHand}/menuButton");
        action.AddBinding("<XRController>{LeftHand}/menu");
        action.AddBinding("<Keyboard>/p");
        pause.toggleAction = new InputActionProperty(action);

        // World-space canvas, 0.42 x 0.32 m, opaque.
        var canvasGo = new GameObject("Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(TrackedDeviceGraphicRaycaster));
        canvasGo.transform.SetParent(root.transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)canvasGo.transform;
        rt.sizeDelta = new Vector2(420, 320);
        rt.localScale = Vector3.one * 0.001f;

        var bg = Panel("Background", rt, new Color(0.11f, 0.13f, 0.16f, 1f));
        Stretch(bg.rectTransform);
        var title = Label("Title", rt, "Paused", 44, FontStyle.Bold);
        Place(title.rectTransform, new Vector2(0, 110), new Vector2(380, 60));

        pause.resumeButton = MakeButton("Resume", rt, new Vector2(0, 30), new Color(0.18f, 0.55f, 0.32f));
        pause.restartButton = MakeButton("Restart", rt, new Vector2(0, -45), new Color(0.25f, 0.33f, 0.45f));
        pause.quitButton = MakeButton("Quit", rt, new Vector2(0, -120), new Color(0.55f, 0.20f, 0.18f));
        pause.menu = canvas;
        canvasGo.SetActive(false);

        Save(root, PausePrefab);
    }

    static Button MakeButton(string text, RectTransform parent, Vector2 pos, Color color)
    {
        var img = Panel(text + " Button", parent, color);
        Place(img.rectTransform, pos, new Vector2(300, 60));
        var b = img.gameObject.AddComponent<Button>();
        var colors = b.colors;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        b.colors = colors;
        var label = Label("Text", img.rectTransform, text, 32, FontStyle.Bold);
        Stretch(label.rectTransform);
        return b;
    }

    static Image Panel(string name, RectTransform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    static Text Label(string name, RectTransform parent, string text, int size, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text; t.fontSize = size; t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = new Color(0.94f, 0.95f, 0.96f);
        t.raycastTarget = false;
        return t;
    }

    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static void Place(RectTransform r, Vector2 pos, Vector2 size) { r.anchoredPosition = pos; r.sizeDelta = size; }

    // ------------------------------------------------------------------ penlight

    [MenuItem("Tools/ER Responder/Ayesha/3. Penlight")]
    public static void BuildPenlight()
    {
        var body = Mat("PenlightBody", new Color(0.12f, 0.22f, 0.45f), 0.5f);
        var steel = Mat("PenlightSteel", new Color(0.72f, 0.74f, 0.77f), 0.75f);
        var lensOff = Mat("PenlightLensOff", new Color(0.55f, 0.56f, 0.52f), 0.8f);
        var lensOn = Mat("PenlightLensOn", new Color(1f, 0.97f, 0.85f), 0.8f, new Color(1f, 0.92f, 0.7f) * 2.5f);

        var root = new GameObject("Penlight");
        // Length 0.14 m along +Z; the tip (beam) is at +Z.
        Shape(PrimitiveType.Cylinder, "Body", root.transform, Vector3.zero, new Vector3(0.013f, 0.065f, 0.013f), body, Quaternion.Euler(90, 0, 0));
        Shape(PrimitiveType.Cylinder, "Head", root.transform, new Vector3(0, 0, 0.062f), new Vector3(0.015f, 0.008f, 0.015f), steel, Quaternion.Euler(90, 0, 0));
        Shape(PrimitiveType.Cube, "Pocket Clip", root.transform, new Vector3(0, 0.008f, -0.025f), new Vector3(0.004f, 0.002f, 0.05f), steel);
        var lens = Shape(PrimitiveType.Cylinder, "Lens", root.transform, new Vector3(0, 0, 0.0705f), new Vector3(0.011f, 0.0008f, 0.011f), lensOff, Quaternion.Euler(90, 0, 0));

        var tip = new GameObject("Tip").transform;
        tip.SetParent(root.transform, false);
        tip.localPosition = new Vector3(0, 0, 0.072f);
        var light = tip.gameObject.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = new Color(1f, 0.95f, 0.85f);
        light.intensity = 1.5f;
        light.shadows = LightShadows.None;
        light.enabled = false;

        var col = root.AddComponent<CapsuleCollider>();
        col.direction = 2; col.radius = 0.008f; col.height = 0.145f;
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 0.05f;
        MakeGrabbable(root);
        var inst = root.AddComponent<Instrument>();
        inst.kind = InstrumentKind.Penlight;
        SetDisplayName(inst, "Penlight");

        var pl = root.AddComponent<Penlight>();
        pl.tip = tip; pl.beamLight = light;
        pl.lens = lens.GetComponent<Renderer>();
        pl.lensOff = lensOff; pl.lensOn = lensOn;
        pl.audioSource = AddAudio(root, spatial: true);
        pl.clickClip = Clip("Snap.wav");

        Save(root, PenlightPrefab);
    }

    // ------------------------------------------------------------------ triage tags

    [MenuItem("Tools/ER Responder/Ayesha/4. Triage Tags")]
    public static void BuildTriageTags()
    {
        Directory.CreateDirectory(TagDir);
        var strapMat = Mat("TagStrap", new Color(0.85f, 0.85f, 0.82f), 0.2f);
        var colours = new (TriageCategory cat, Color c)[]
        {
            (TriageCategory.Red, new Color(0.85f, 0.12f, 0.10f)),
            (TriageCategory.Yellow, new Color(0.96f, 0.80f, 0.12f)),
            (TriageCategory.Green, new Color(0.15f, 0.62f, 0.25f)),
            (TriageCategory.Black, new Color(0.08f, 0.08f, 0.09f)),
        };

        var prefabs = new TriageTag[colours.Length];
        for (int i = 0; i < colours.Length; i++)
        {
            var (cat, c) = colours[i];
            var root = new GameObject($"TriageTag_{cat}");
            Shape(PrimitiveType.Cube, "Card", root.transform, Vector3.zero, new Vector3(0.055f, 0.004f, 0.085f), Mat($"Tag{cat}", c, 0.25f));
            Shape(PrimitiveType.Cube, "Strap", root.transform, new Vector3(0, 0.0005f, 0.052f), new Vector3(0.012f, 0.004f, 0.03f), strapMat);
            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(0.055f, 0.006f, 0.11f); box.center = new Vector3(0, 0, 0.012f);
            root.AddComponent<Rigidbody>().mass = 0.01f;
            MakeGrabbable(root);
            var inst = root.AddComponent<Instrument>();
            inst.kind = InstrumentKind.TriageTag;
            SetDisplayName(inst, $"{cat} triage tag");
            root.AddComponent<TriageTag>().category = cat;
            prefabs[i] = Save(root, $"{TagDir}/TriageTag_{cat}.prefab").GetComponent<TriageTag>();
        }

        // Rack: a flat tray with one slot per colour.
        var rack = new GameObject("TriageTagRack");
        Shape(PrimitiveType.Cube, "Tray", rack.transform, new Vector3(0, 0.005f, 0), new Vector3(0.30f, 0.01f, 0.14f), Mat("TagTray", new Color(0.30f, 0.32f, 0.35f), 0.3f), solid: true);
        var r = rack.AddComponent<TriageTagRack>();
        r.slots = prefabs.Select((p, i) =>
        {
            var anchor = new GameObject($"Slot_{p.category}").transform;
            anchor.SetParent(rack.transform, false);
            anchor.localPosition = new Vector3(-0.105f + i * 0.07f, 0.015f, 0);
            return new TriageTagRack.Slot { prefab = p, anchor = anchor };
        }).ToArray();
        Save(rack, RackPrefab);
    }

    // ------------------------------------------------------------------ patient avatar

    [MenuItem("Tools/ER Responder/Ayesha/5. Patient Avatar")]
    public static void BuildPatientAvatar()
    {
        var skin = Mat("PatientSkin", new Color(0.78f, 0.58f, 0.45f), 0.3f);
        var gown = Mat("PatientGown", new Color(0.55f, 0.70f, 0.82f), 0.15f);
        var sheet = Mat("PatientSheet", new Color(0.86f, 0.88f, 0.90f), 0.1f);
        var hair = Mat("PatientHair", new Color(0.12f, 0.09f, 0.07f), 0.3f);
        var white = Mat("EyeWhite", new Color(0.95f, 0.95f, 0.93f), 0.7f);
        var iris = Mat("EyeIris", new Color(0.36f, 0.22f, 0.12f), 0.6f);
        var pupil = Mat("EyePupil", new Color(0.01f, 0.01f, 0.01f), 0.9f);
        var lips = Mat("PatientLips", new Color(0.62f, 0.36f, 0.33f), 0.3f);

        // Root sits on the mattress surface. The patient lies on their back along Z, head toward +Z,
        // so their right side is +X.
        var root = new GameObject("PatientAvatar");
        var vitals = root.AddComponent<PatientVitals>();

        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);
        Shape(PrimitiveType.Cube, "Torso", body, new Vector3(0, 0.11f, 0.12f), new Vector3(0.40f, 0.20f, 0.62f), gown);
        Shape(PrimitiveType.Cube, "Legs (sheet)", body, new Vector3(0, 0.08f, -0.55f), new Vector3(0.40f, 0.14f, 0.78f), sheet);
        Shape(PrimitiveType.Capsule, "Neck", body, new Vector3(0, 0.10f, 0.47f), new Vector3(0.09f, 0.05f, 0.09f), skin, Quaternion.Euler(90, 0, 0));
        Shape(PrimitiveType.Sphere, "Head", body, new Vector3(0, 0.11f, 0.62f), new Vector3(0.17f, 0.19f, 0.21f), skin);
        Shape(PrimitiveType.Sphere, "Hair", body, new Vector3(0, 0.09f, 0.655f), new Vector3(0.175f, 0.17f, 0.19f), hair);
        Shape(PrimitiveType.Sphere, "Nose", body, new Vector3(0, 0.205f, 0.605f), new Vector3(0.022f, 0.03f, 0.035f), skin);
        Shape(PrimitiveType.Cube, "Mouth", body, new Vector3(0, 0.188f, 0.562f), new Vector3(0.04f, 0.006f, 0.01f), lips);
        foreach (float side in new[] { 1f, -1f })
        {
            string s = side > 0 ? "Right" : "Left";
            float x = 0.25f * side;
            Shape(PrimitiveType.Capsule, $"{s} Upper Arm", body, new Vector3(x, 0.09f, 0.27f), new Vector3(0.08f, 0.14f, 0.08f), gown, Quaternion.Euler(90, 0, 0));
            Shape(PrimitiveType.Capsule, $"{s} Forearm", body, new Vector3(x, 0.08f, -0.01f), new Vector3(0.07f, 0.12f, 0.07f), skin, Quaternion.Euler(90, 0, 0));
            Shape(PrimitiveType.Sphere, $"{s} Hand", body, new Vector3(x, 0.07f, -0.20f), new Vector3(0.08f, 0.04f, 0.11f), skin);
            Shape(PrimitiveType.Capsule, $"{s} Index Finger", body, new Vector3(x - 0.02f * side, 0.07f, -0.28f), new Vector3(0.017f, 0.03f, 0.017f), skin, Quaternion.Euler(90, 0, 0));
        }

        // Eyes: up (+Y) is the gaze direction, so a penlight held above the face shines in.
        var eyesGo = new GameObject("Eyes");
        eyesGo.transform.SetParent(root.transform, false);
        var eyes = eyesGo.AddComponent<PatientEyes>();
        var eyeRoots = new Transform[2];
        var pupils = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1f : -1f;
            var eye = new GameObject(i == 0 ? "Right Eye" : "Left Eye").transform;
            eye.SetParent(eyesGo.transform, false);
            eye.localPosition = new Vector3(0.035f * side, 0.195f, 0.64f);
            Shape(PrimitiveType.Sphere, "Eyeball", eye, new Vector3(0, -0.004f, 0), Vector3.one * 0.024f, white);
            Shape(PrimitiveType.Cylinder, "Iris", eye, new Vector3(0, 0.0082f, 0), new Vector3(0.0115f, 0.0004f, 0.0115f), iris);
            pupils[i] = Shape(PrimitiveType.Cylinder, "Pupil", eye, new Vector3(0, 0.0088f, 0), new Vector3(0.0042f, 0.0004f, 0.0042f), pupil).transform;
            eyeRoots[i] = eye;
        }
        eyes.patient = vitals;
        eyes.eyes = eyeRoots;
        eyes.pupils = pupils;

        // Sockets: same pattern as Musab's test patient, plus the wrist for triage tags.
        var marker = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Instruments/SocketMarker.mat");
        var sockets = new GameObject("Sockets").transform;
        sockets.SetParent(root.transform, false);
        Socket(sockets, "Socket_Fingertip", new Vector3(0.23f, 0.09f, -0.31f), 0.038f, InstrumentKind.PulseOximeter, BodySite.Fingertip, marker);
        Socket(sockets, "Socket_UpperArm", new Vector3(0.25f, 0.13f, 0.27f), 0.085f, InstrumentKind.BloodPressureCuff, BodySite.UpperArm, marker);
        Socket(sockets, "Socket_Chest", new Vector3(0f, 0.23f, 0.24f), 0.065f, InstrumentKind.Stethoscope, BodySite.Chest, marker);
        Socket(sockets, "Socket_Wrist", new Vector3(-0.25f, 0.12f, -0.12f), 0.06f, InstrumentKind.TriageTag, BodySite.Wrist, marker);

        BuildBodyColliders(root);

        Directory.CreateDirectory(Path.GetDirectoryName(PatientPrefab));
        Save(root, PatientPrefab);
    }

    /// <summary>
    /// Simple solid shapes in the form of the patient, so dropped items rest on them. They sit on their own child of
    /// the root: the visual upgrade deletes the children of Body, and breathing scales the Torso. Replaced if present.
    /// </summary>
    static void BuildBodyColliders(GameObject root)
    {
        var old = root.transform.Find("Colliders");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var go = new GameObject("Colliders");
        go.transform.SetParent(root.transform, false);

        void Box(Vector3 centre, Vector3 size) { var c = go.AddComponent<BoxCollider>(); c.center = centre; c.size = size; }
        void Limb(Vector3 centre, float radius, float length)   // along the body (Z)
        {
            var c = go.AddComponent<CapsuleCollider>();
            c.center = centre; c.radius = radius; c.height = length; c.direction = 2;
        }
        Box(new Vector3(0f, 0.1025f, 0.12f), new Vector3(0.38f, 0.205f, 0.62f));      // torso
        Box(new Vector3(0f, 0.11f, -0.10f), new Vector3(0.34f, 0.22f, 0.24f));        // belly and hips under the blanket
        Box(new Vector3(0f, 0.075f, -0.56f), new Vector3(0.36f, 0.15f, 0.72f));       // legs under the blanket
        Box(new Vector3(0f, 0.11f, -0.925f), new Vector3(0.28f, 0.22f, 0.10f));       // feet
        Limb(new Vector3(0f, 0.097f, 0.49f), 0.046f, 0.16f);                          // neck
        var head = go.AddComponent<SphereCollider>();
        head.center = new Vector3(0f, 0.11f, 0.62f); head.radius = 0.095f;
        foreach (float side in new[] { 1f, -1f })
        {
            Limb(new Vector3(0.25f * side, 0.092f, 0.26f), 0.046f, 0.30f);            // upper arm and sleeve
            Limb(new Vector3(0.25f * side, 0.078f, -0.005f), 0.037f, 0.33f);          // forearm: top 0.115, just under Sana's wound (0.117)
            Box(new Vector3(0.25f * side, 0.066f, -0.23f), new Vector3(0.085f, 0.035f, 0.17f));   // hand
        }
        go.AddComponent<PatientBodyColliders>();
    }

    static void Socket(Transform parent, string name, Vector3 pos, float radius, InstrumentKind accepts, BodySite site, Material markerMat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var trigger = go.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = radius;
        var socket = go.AddComponent<InstrumentSocket>();
        socket.accepts = accepts;
        socket.site = site;
        socket.requireReleaseBeforeSnap = true;

        var m = Shape(PrimitiveType.Sphere, "Marker", go.transform, Vector3.zero, Vector3.one * 0.022f, markerMat);
        var indicator = go.AddComponent<SocketIndicator>();
        indicator.marker = m.GetComponent<Renderer>();
        indicator.audioSource = AddAudio(go, spatial: true);
        indicator.snapClip = Clip("Snap.wav");
        indicator.wrongClip = Clip("WrongBuzz.wav");
        go.AddComponent<SnapOutlineFeedback>();
    }

    // ------------------------------------------------------------------ scenes

    /// <summary>Adds the feedback service and pause menu (with its ray) to a scene that has the rig.</summary>
    internal static void AddSessionSystems(GameObject rig, Transform systems)
    {
        var feedback = AssetDatabase.LoadAssetAtPath<GameObject>(FeedbackPrefab);
        var pausePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefab);
        if (feedback == null || pausePrefab == null) return; // not built yet

        if (Object.FindAnyObjectByType<FeedbackService>(FindObjectsInactive.Include) == null)
            ((GameObject)PrefabUtility.InstantiatePrefab(feedback)).transform.SetParent(systems, false);

        var pause = Object.FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (pause == null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pausePrefab);
            go.transform.SetParent(systems, false);
            pause = go.GetComponent<PauseMenu>();
        }

        // One SessionData for the whole play session (Sana's), using her SessionSettings asset.
        var sessionSettings = AssetDatabase.LoadAssetAtPath<ERResponder.Session.SessionSettings>("Assets/Data/Session/SessionSettings.asset");
        if (sessionSettings != null && Object.FindAnyObjectByType<ERResponder.Session.SessionData>(FindObjectsInactive.Include) == null)
        {
            var sd = new GameObject("SessionData").AddComponent<ERResponder.Session.SessionData>();
            sd.transform.SetParent(systems, false);
            var so = new SerializedObject(sd);
            so.FindProperty("m_Settings").objectReferenceValue = sessionSettings;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var all = rig.GetComponentsInChildren<Transform>(true);
        var right = all.FirstOrDefault(t => t.name == "Right Controller");
        var cam = all.FirstOrDefault(t => t.name == "Main Camera");
        var ray = all.FirstOrDefault(t => t.name == "Menu Ray");
        if (ray == null && right != null) ray = MakeMenuRay(right).transform;

        pause.rayPointer = ray != null ? ray.gameObject : null;
        pause.head = cam;
        if (cam != null && pause.menu != null) pause.menu.worldCamera = cam.GetComponent<Camera>();
        if (ray != null) ray.gameObject.SetActive(false);
        EditorUtility.SetDirty(pause);

        // Black view while the head is in something solid, and hands that come back after a Restart.
        if (cam != null)
        {
            var fade = cam.GetComponent<ERResponder.Rig.HeadFade>();
            if (fade == null) fade = cam.gameObject.AddComponent<ERResponder.Rig.HeadFade>();
            fade.fadeMaterial = HeadFadeMaterial();
            EditorUtility.SetDirty(fade);
        }
        var modality = rig.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true);
        if (modality != null && modality.GetComponent<ERResponder.Rig.ControllerRecovery>() == null)
            modality.gameObject.AddComponent<ERResponder.Rig.ControllerRecovery>();
    }

    static Material HeadFadeMaterial()
    {
        string path = $"{FeedbackMatDir}/HeadFade.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("ERResponder/HeadFade"));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static GameObject MakeMenuRay(Transform rightController)
    {
        var go = new GameObject("Menu Ray", typeof(LineRenderer));
        go.transform.SetParent(rightController, false);
        var ray = go.AddComponent<XRRayInteractor>();
        ray.interactionLayers = 0;           // UI only: never grabs anything
        ray.enableUIInteraction = true;
        ray.maxRaycastDistance = 5f;
        var press = ActionRef("XRI Right Interaction/UI Press");
        var pressValue = ActionRef("XRI Right Interaction/UI Press Value");
        ray.uiPressInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
        ray.uiPressInput.inputActionReferencePerformed = press;
        ray.uiPressInput.inputActionReferenceValue = pressValue;

        var line = go.GetComponent<LineRenderer>();
        line.widthMultiplier = 0.004f;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = Mat("MenuRayLine", new Color(0.85f, 0.9f, 1f), 0f, new Color(0.6f, 0.7f, 1f));
        var visual = go.AddComponent<XRInteractorLineVisual>();
        visual.lineLength = 3f;
        return go;
    }

    [MenuItem("Tools/ER Responder/Ayesha/6. Add Systems to ER_Persistent")]
    public static void AddToPersistentScene()
    {
        var scene = EditorSceneManager.OpenScene(PersistentScene, OpenSceneMode.Single);
        var rig = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("XR Origin"));
        var systems = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Systems");
        if (rig == null || systems == null) { Debug.LogError("[AyeshaBuilder] ER_Persistent has no rig or Systems"); return; }
        AddSessionSystems(rig, systems.transform);
        ERSceneBuilder.PlaceAtStart(rig);
        ERSceneBuilder.ConfigureRig(rig);   // snap turn and eye height, in place: keeps the bakes and SessionLogWriter
        EditorSceneManager.SaveScene(scene);
    }

    [MenuItem("Tools/ER Responder/Ayesha/7. Build Test_Ayesha")]
    public static void BuildTestScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var systems = new GameObject("Systems").transform;
        new GameObject("XR Interaction Manager", typeof(XRInteractionManager)).transform.SetParent(systems);
        new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule)).transform.SetParent(systems);

        var rig = ERSceneBuilder.CreateRigAndSimulator();
        rig.transform.SetPositionAndRotation(new Vector3(0, 0, 1.55f), Quaternion.Euler(0, 180, 0));
        AddSessionSystems(rig, systems);

        var room = new GameObject("Room").transform;
        var lightGo = new GameObject("Key Light", typeof(Light));
        lightGo.transform.SetParent(room);
        lightGo.transform.rotation = Quaternion.Euler(55, 150, 0);
        var sun = lightGo.GetComponent<Light>();
        sun.type = LightType.Directional; sun.shadows = LightShadows.None; sun.intensity = 0.9f;

        var floorMat = Mat("TestFloor", new Color(0.55f, 0.57f, 0.6f), 0.2f);
        var frameMat = Mat("TestBedFrame", new Color(0.70f, 0.72f, 0.75f), 0.5f);
        var mattressMat = Mat("TestMattress", new Color(0.90f, 0.91f, 0.92f), 0.1f);
        var trolleyMat = Mat("TestTrolley", new Color(0.62f, 0.64f, 0.67f), 0.6f);
        Shape(PrimitiveType.Cube, "Floor", room, new Vector3(0, -0.05f, 0.3f), new Vector3(5, 0.1f, 5), floorMat, solid: true).isStatic = true;

        var patientPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PatientPrefab);
        var profiles = new[] { "Patient_P1", "Patient_P2" }.Select(p => AssetDatabase.LoadAssetAtPath<PatientVitalsProfile>($"{DataDir}/{p}.asset")).ToArray();
        var boxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/BedsideUIBox.prefab");
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -0.8f : 0.8f;
            var bed = new GameObject($"Bed {i + 1}").transform;
            bed.SetParent(room);
            bed.position = new Vector3(x, 0, 0);
            Shape(PrimitiveType.Cube, "Frame", bed, new Vector3(0, 0.35f, 0), new Vector3(0.9f, 0.6f, 2.0f), frameMat, solid: true);
            Shape(PrimitiveType.Cube, "Mattress", bed, new Vector3(0, 0.70f, 0), new Vector3(0.88f, 0.2f, 1.98f), mattressMat, solid: true);

            var patient = (GameObject)PrefabUtility.InstantiatePrefab(patientPrefab);
            patient.name = profiles[i] != null ? profiles[i].displayName : $"Patient {i + 1}";
            patient.transform.position = new Vector3(x, 0.8f, 0);
            patient.GetComponent<PatientVitals>().profile = profiles[i];

            if (boxPrefab != null)
            {
                var box = (GameObject)PrefabUtility.InstantiatePrefab(boxPrefab);
                // UI roots keep their position in anchoredPosition, so set that and record it on the instance.
                var rt = (RectTransform)box.transform;
                rt.anchoredPosition3D = new Vector3(x + (i == 0 ? -0.6f : 0.6f), 1.35f, 0.55f);
                rt.rotation = Quaternion.Euler(0, 180, 0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(rt);
                var uiBox = box.GetComponentInChildren<BedsideUIBox>(true);
                var binder = box.GetComponentInChildren<BedsideUIBinder>(true);
                if (binder == null) binder = box.AddComponent<BedsideUIBinder>();
                binder.box = uiBox;
                binder.patientRoot = patient.transform;
                binder.patientName = patient.name;
            }
        }

        // Trolley between the beds, by the patients' heads.
        var trolley = new GameObject("Trolley").transform;
        trolley.SetParent(room);
        trolley.position = new Vector3(0, 0, 0.75f);
        Shape(PrimitiveType.Cube, "Top", trolley, new Vector3(0, 0.78f, 0), new Vector3(0.6f, 0.04f, 0.6f), trolleyMat, solid: true);
        Shape(PrimitiveType.Cube, "Leg", trolley, new Vector3(0, 0.38f, 0), new Vector3(0.06f, 0.76f, 0.06f), trolleyMat, solid: true);
        Shape(PrimitiveType.Cube, "Base", trolley, new Vector3(0, 0.03f, 0), new Vector3(0.4f, 0.06f, 0.4f), trolleyMat, solid: true);
        const float top = 0.80f;

        // Back of the trolley: BP machine and tag rack. Front (nearest the user): stethoscope and penlight.
        Place("Assets/Prefabs/Instruments/BPMachine/BPMachine.prefab", new Vector3(-0.08f, top + 0.17f, 0.60f), Quaternion.Euler(0, 180, 0));
        Place(RackPrefab, new Vector3(0.13f, top, 0.53f), Quaternion.identity);
        Place("Assets/Prefabs/Instruments/Stethoscope/Stethoscope.prefab", new Vector3(0.15f, top + 0.015f, 0.86f), Quaternion.identity);
        Place(PenlightPrefab, new Vector3(-0.08f, top + 0.012f, 0.97f), Quaternion.Euler(0, 90, 0));

        var selfTest = new GameObject("SelfTest (turned on by the PlayMode test)", typeof(AyeshaSelfTest));
        selfTest.SetActive(false);

        Directory.CreateDirectory(Path.GetDirectoryName(TestScene));
        EditorSceneManager.SaveScene(scene, TestScene);
    }

    static void Place(string prefabPath, Vector3 pos, Quaternion rot)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning($"[AyeshaBuilder] Missing prefab {prefabPath}"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(pos, rot);
    }

    // ------------------------------------------------------------------ helpers

    static GameObject Save(GameObject root, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
        Quaternion? rot = null, bool solid = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static Material Mat(string name, Color color, float smoothness, Color? emission = null)
    {
        Directory.CreateDirectory(MatDir);
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MakeGrabbable(GameObject go)
    {
        var grab = go.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;
        grab.useDynamicAttach = true;
    }

    static void SetDisplayName(Instrument inst, string displayName)
    {
        var so = new SerializedObject(inst);
        so.FindProperty("m_DisplayName").stringValue = displayName;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static AudioSource AddAudio(GameObject go, bool spatial)
    {
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = spatial ? 1f : 0f;
        a.minDistance = 0.3f;
        a.maxDistance = 8f;
        return a;
    }

    static AudioClip Clip(string file)
    {
        var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{file}");
        if (c == null) Debug.LogWarning($"[AyeshaBuilder] Audio clip not found: {file}");
        return c;
    }

    static InputActionReference ActionRef(string mapAndAction)
    {
        var r = AssetDatabase.LoadAllAssetsAtPath(InputActions).OfType<InputActionReference>()
            .FirstOrDefault(x => x.action != null && $"{x.action.actionMap.name}/{x.action.name}" == mapAndAction);
        if (r == null) Debug.LogError($"[AyeshaBuilder] Input action not found: {mapAndAction}");
        return r;
    }

    // Batch entry point: Unity.exe -batchmode -projectPath . -executeMethod AyeshaBuilder.BuildAllBatch -quit
    public static void BuildAllBatch()
    {
        BuildProfiles();
        BuildFeedbackPrefab();
        BuildPausePrefab();
        BuildPenlight();
        BuildTriageTags();
        BuildPatientAvatar();
        VisualUpgrade();               // detailed patient, penlight and tag models (in place)
        AddToPersistentScene();
        BuildTestScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[AyeshaBuilder] Build All done");
    }
}
