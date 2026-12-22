// Finishes the rooms after Maheen's and Sana's builders have run:
//  - Triage Bay: bedside tables with patient monitors (beeping with each heartbeat), curtains between
//    the beds, breathing sounds on every patient, Musab's tutorial station at the entrance.
//  - Corridor: a sign to the Trauma Bay.
//  - Trauma Bay: a patient (P5) lying on the bed with the wound moved onto their right forearm, a
//    monitor and breathing sounds.
//  - ER_Persistent: the session log writer next to SessionData.
// Everything goes in an "Extras" group under each room root, which the room builders never delete,
// so re-run this (Tools > ER Responder > Finish > 1. Room Extras) after anyone rebuilds a room.
// Lighting and occlusion bakes are separate menu items (2 and 3) because they take a few minutes.
using System.IO;
using System.Linq;
using ERResponder.Environment;
using ERResponder.Patients;
using ERResponder.Session;
using ERResponder.TraumaBay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static partial class AyeshaBuilder
{
    const string ExtrasGroup = "Extras";
    const string MonitorPrefab = "Assets/Prefabs/Environment/PatientMonitor.prefab";
    const string EnvAudioDir = "Assets/Audio/Environment";

    [MenuItem("Tools/ER Responder/Finish/1. Room Extras")]
    public static void FinishRooms()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        FinishRoomsBatch();
    }

    public static void FinishRoomsBatch()
    {
        UpdateBreathingRates();
        var p5 = TraumaPatientProfile();
        BuildMonitorPrefab();
        RoomSurfaces();                // floor and wall finishes (materials)
        UpgradeOximeter();             // Maheen: rounded oximeter with a bezelled screen
        TraumaToolDetails();           // Sana: metal, labels and textures on the Trauma Bay tools
        FinishTriageBay();
        FinishCorridor();
        FinishTraumaBay(p5);
        AddSessionLogWriter();
        AssetDatabase.SaveAssets();
        Debug.Log("[Finish] Room extras done");
    }

    // ------------------------------------------------------------------ data

    static void UpdateBreathingRates()
    {
        void Set(string file, int rr, bool irregular)
        {
            var p = AssetDatabase.LoadAssetAtPath<PatientVitalsProfile>($"{DataDir}/{file}.asset");
            if (p == null) return;
            p.respiratoryRate = rr; p.irregularBreathing = irregular;
            EditorUtility.SetDirty(p);
        }
        Set("Patient_P1", 16, false);
        Set("Patient_P2", 9, true);
        Set("Patient_P3", 30, false);
        Set("Patient_P4", 20, false);
    }

    /// <summary>A separate patient for the Trauma Bay, so P1 isn't lying in two rooms at once.</summary>
    static PatientVitalsProfile TraumaPatientProfile()
    {
        Profile("Patient_P5", "P5", "Patient 5", "Deep cut on the right forearm. Bleeding controlled, alert and talking.",
            97, 92, 128, 84, PupilState.Reactive, Clip("HeartNormal.wav"), "92 bpm, regular", Clip("LungsClear.wav"), "clear",
            TriageCategory.Yellow);
        var p5 = AssetDatabase.LoadAssetAtPath<PatientVitalsProfile>($"{DataDir}/Patient_P5.asset");
        p5.respiratoryRate = 18; p5.irregularBreathing = false;
        EditorUtility.SetDirty(p5);

        var settings = AssetDatabase.LoadAssetAtPath<SessionSettings>("Assets/Data/Session/SessionSettings.asset");
        if (settings != null)
        {
            settings.traumaPatient = p5;
            EditorUtility.SetDirty(settings);
        }
        return p5;
    }

    // ------------------------------------------------------------------ monitor prefab

    static void BuildMonitorPrefab()
    {
        var shell = Mat("MonitorShell", new Color(0.82f, 0.83f, 0.84f), 0.4f);
        var root = new GameObject("PatientMonitor");
        // Body 0.30 x 0.22 x 0.07 m, screen on the +Z face (front). Pivot at the bottom centre.
        Shape(PrimitiveType.Cube, "Body", root.transform, new Vector3(0, 0.13f, 0), new Vector3(0.30f, 0.22f, 0.07f), shell);
        Shape(PrimitiveType.Cube, "Stand", root.transform, new Vector3(0, 0.01f, 0), new Vector3(0.14f, 0.02f, 0.10f), shell);

        var canvasGo = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
        canvasGo.transform.SetParent(root.transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)canvasGo.transform;
        rt.sizeDelta = new Vector2(260, 180);
        rt.localScale = Vector3.one * 0.001f;
        rt.localPosition = new Vector3(0, 0.13f, 0.0355f);
        rt.localRotation = Quaternion.Euler(0, 180, 0);     // readable from the front (+Z side)
        var bg = Panel("Background", rt, new Color(0.03f, 0.04f, 0.05f));
        Stretch(bg.rectTransform);

        Text Field(string label, Vector2 pos, Color c, int size)
        {
            var l = Label(label + " Label", rt, label, 18, FontStyle.Bold);
            l.color = c; l.alignment = TextAnchor.UpperLeft;
            Place(l.rectTransform, pos + new Vector2(0, 26), new Vector2(120, 24));
            var v = Label(label + " Value", rt, "--", size, FontStyle.Bold);
            v.color = c; v.alignment = TextAnchor.UpperLeft;
            Place(v.rectTransform, pos - new Vector2(0, 8), new Vector2(120, size + 6));
            return v;
        }
        var green = new Color(0.30f, 0.95f, 0.45f);
        var cyan = new Color(0.30f, 0.85f, 1f);
        var white = new Color(0.92f, 0.93f, 0.95f);
        var yellow = new Color(1f, 0.85f, 0.25f);
        var mon = root.AddComponent<PatientMonitor>();
        mon.heartRateText = Field("HR", new Vector2(-62, 40), green, 44);
        mon.spo2Text = Field("SpO2 %", new Vector2(62, 40), cyan, 44);
        mon.bloodPressureText = Field("NIBP", new Vector2(-62, -46), white, 30);
        mon.breathingText = Field("RR", new Vector2(62, -46), yellow, 30);
        var heart = Panel("Beat", rt, green);
        Place(heart.rectTransform, new Vector2(-12, 66), new Vector2(14, 14));
        mon.heartSymbol = heart;
        mon.audioSource = AddAudio(root, spatial: true);
        mon.audioSource.minDistance = 0.4f; mon.audioSource.maxDistance = 5f;
        mon.beepClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{EnvAudioDir}/MonitorBeep.wav");
        Save(root, MonitorPrefab);
    }

    // ------------------------------------------------------------------ Triage Bay

    static void FinishTriageBay()
    {
        var (scene, extras) = OpenExtras("Assets/Scenes/ER_TriageBay.unity", "TriageBay_Root");
        var wood = Mat("BedsideTable", new Color(0.78f, 0.80f, 0.82f), 0.3f);
        var curtainMat = Mat("Curtain", new Color(0.58f, 0.74f, 0.70f), 0.05f);
        var railMat = Mat("CurtainRail", new Color(0.70f, 0.72f, 0.75f), 0.6f);

        var patients = Object.FindObjectsByType<PatientVitals>(FindObjectsSortMode.None)
            .Where(p => p.gameObject.scene == scene).OrderBy(p => p.patientId).ToArray();
        foreach (var p in patients)
        {
            // The patient root sits on the mattress with the bed's rotation; head toward local +Z (the wall).
            float side = Mathf.Sign(p.transform.position.x);
            var bedFloor = new Vector3(p.transform.position.x, 0, p.transform.position.z);
            var rot = p.transform.rotation;
            float lx = side > 0 ? 0.72f : -0.72f;   // on the bed's world -Z side, by the head

            var group = new GameObject($"{p.patientId} bedside").transform;
            group.SetParent(extras, false);
            group.SetPositionAndRotation(bedFloor + rot * new Vector3(lx, 0, 0.62f), rot);
            var table = Shape(PrimitiveType.Cube, "Bedside Table", group, new Vector3(0, 0.36f, 0), new Vector3(0.42f, 0.72f, 0.42f), wood, solid: true);
            Shape(PrimitiveType.Cube, "Table Top", group, new Vector3(0, 0.735f, 0), new Vector3(0.46f, 0.03f, 0.46f), wood, solid: true);
            SetRoomStatic(group.gameObject);

            AddMonitor(group, new Vector3(0, 0.75f, 0), p, new Vector3(0, 1.5f, group.position.z));
            AddBreathing(p);
        }

        // Curtains between the front and back beds on each side, wall to aisle, opaque.
        foreach (float side in new[] { -1f, 1f })
        {
            var c = new GameObject(side > 0 ? "Curtain East" : "Curtain West").transform;
            c.SetParent(extras, false);
            c.position = new Vector3(side * 1.65f, 0, -1.40f);
            const int pleats = 8;
            float width = 2.06f;
            for (int i = 0; i < pleats; i++)
            {
                float x = -width / 2 + (i + 0.5f) * width / pleats;
                float z = (i % 2 == 0 ? 0.015f : -0.015f);
                Shape(PrimitiveType.Cube, $"Pleat {i + 1}", c, new Vector3(x, 1.1f, z), new Vector3(width / pleats + 0.01f, 1.85f, 0.015f), curtainMat, solid: true);
            }
            Shape(PrimitiveType.Cylinder, "Rail", c, new Vector3(0, 2.08f, 0), new Vector3(0.025f, width / 2, 0.025f), railMat, Quaternion.Euler(0, 0, 90));
            SetRoomStatic(c.gameObject);
        }

        // Musab's tutorial station at the entrance, front-left of where the user starts (origin, facing +Z).
        var tutorial = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Environment/Tutorial/TutorialStation.prefab");
        if (tutorial != null)
        {
            var t = (GameObject)PrefabUtility.InstantiatePrefab(tutorial, extras);
            t.transform.SetPositionAndRotation(new Vector3(-1.3f, 0f, 0.72f), Quaternion.Euler(0, -60f, 0));
        }

        TriageBayDetails(extras);
        Save(scene);
    }

    // ------------------------------------------------------------------ corridor

    static void FinishCorridor()
    {
        var (scene, extras) = OpenExtras("Assets/Scenes/ER_Corridor.unity", "Corridor_Root");
        // Sign over the Trauma Bay door, readable when walking from the Triage Bay (+Z).
        var signGo = new GameObject("Sign: Trauma Bay", typeof(RectTransform), typeof(Canvas));
        signGo.transform.SetParent(extras, false);
        var rt = (RectTransform)signGo.transform;
        signGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        rt.sizeDelta = new Vector2(600, 120);
        rt.localScale = Vector3.one * 0.001f;
        rt.position = new Vector3(0, 2.25f, 3.75f);
        rt.rotation = Quaternion.identity;
        var bg = Panel("Background", rt, new Color(0.12f, 0.36f, 0.62f));
        Stretch(bg.rectTransform);
        var text = Label("Text", rt, "TRAUMA BAY", 56, FontStyle.Bold);
        Stretch(text.rectTransform);

        var back = Object.Instantiate(signGo, extras);
        back.name = "Sign: Triage Bay";
        var brt = (RectTransform)back.transform;
        brt.position = new Vector3(0, 2.25f, 1.45f);
        brt.rotation = Quaternion.Euler(0, 180, 0);
        back.GetComponentInChildren<Text>().text = "TRIAGE BAY";
        CorridorDetails(extras);
        Save(scene);
    }

    // ------------------------------------------------------------------ Trauma Bay

    static void FinishTraumaBay(PatientVitalsProfile profile)
    {
        var (scene, extras) = OpenExtras("Assets/Scenes/ER_TraumaBay.unity", "TraumaBay_Root");
        var room = extras.parent;

        // Patient on the bed (bed centre at room (0, 0, 0.6), head toward +Z), right forearm at x 0.22.
        var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PatientPrefab), extras);
        avatar.name = profile.displayName;
        const float mattress = 0.80f;
        var avatarLocal = new Vector3(-0.03f, mattress, 0.70f);
        avatar.transform.SetPositionAndRotation(room.TransformPoint(avatarLocal), room.rotation);
        avatar.GetComponent<PatientVitals>().profile = profile;
        // Only the wound matters here: the avatar's instrument sockets stay off.
        foreach (var s in avatar.GetComponentsInChildren<ERResponder.Instruments.InstrumentSocket>(true))
            s.gameObject.SetActive(false);
        AddBreathing(avatar.GetComponent<PatientVitals>());

        // Move Sana's wound onto the top of the right forearm (avatar local (0.25, 0.115, -0.01)).
        var wound = Object.FindObjectsByType<WoundSite>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(w => w.gameObject.scene == scene);
        if (wound != null)
        {
            var woundRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(wound.gameObject) ?? wound.gameObject;
            Vector3 offsetFromRoot = woundRoot.transform.position - wound.transform.position;
            Vector3 target = avatar.transform.TransformPoint(new Vector3(0.25f, 0.117f, -0.01f));
            woundRoot.transform.position = target + offsetFromRoot;
            PrefabUtility.RecordPrefabInstancePropertyModifications(woundRoot.transform);
        }
        else Debug.LogWarning("[Finish] No WoundSite in ER_TraumaBay");

        // Monitor on a small table on the far (left) side of the bed, facing the work position.
        var wood = Mat("BedsideTable", new Color(0.78f, 0.80f, 0.82f), 0.3f);
        var table = new GameObject("P5 bedside").transform;
        table.SetParent(extras, false);
        table.position = room.TransformPoint(new Vector3(-0.75f, 0, 1.30f));
        Shape(PrimitiveType.Cube, "Bedside Table", table, new Vector3(0, 0.36f, 0), new Vector3(0.42f, 0.72f, 0.42f), wood, solid: true);
        Shape(PrimitiveType.Cube, "Table Top", table, new Vector3(0, 0.735f, 0), new Vector3(0.46f, 0.03f, 0.46f), wood, solid: true);
        SetRoomStatic(table.gameObject);
        AddMonitor(table, new Vector3(0, 0.75f, 0), avatar.GetComponent<PatientVitals>(), room.TransformPoint(new Vector3(0.75f, 1.5f, 0.55f)),
                   hideUntilMeasured: false);   // no instruments in this room; the patient was measured in triage

        TraumaBayDetails(extras);
        Save(scene);
    }

    // ------------------------------------------------------------------ persistent

    static void AddSessionLogWriter()
    {
        var scene = EditorSceneManager.OpenScene(PersistentScene, OpenSceneMode.Single);
        var sd = Object.FindAnyObjectByType<SessionData>(FindObjectsInactive.Include);
        if (sd == null) { Debug.LogWarning("[Finish] No SessionData in ER_Persistent"); return; }
        if (sd.GetComponent<SessionLogWriter>() == null) sd.gameObject.AddComponent<SessionLogWriter>();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ------------------------------------------------------------------ helpers

    static (Scene scene, Transform extras) OpenExtras(string path, string rootName)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName);
        if (root == null) { root = new GameObject(rootName); }
        var old = root.transform.Find(ExtrasGroup);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var extras = new GameObject(ExtrasGroup).transform;
        extras.SetParent(root.transform, false);
        return (scene, extras);
    }

    static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void AddMonitor(Transform parent, Vector3 localPos, PatientVitals patient, Vector3 lookFrom, bool hideUntilMeasured = true)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonitorPrefab);
        var m = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        m.name = $"Monitor ({patient.patientId})";
        m.transform.localPosition = localPos;
        // Screen (+Z) toward the viewer, upright.
        Vector3 toViewer = lookFrom - m.transform.position;
        toViewer.y = 0;
        if (toViewer.sqrMagnitude > 1e-4f) m.transform.rotation = Quaternion.LookRotation(toViewer.normalized, Vector3.up);
        var mon = m.GetComponent<PatientMonitor>();
        mon.patient = patient;
        mon.hideUntilMeasured = hideUntilMeasured;
        EditorUtility.SetDirty(mon);
        PrefabUtility.RecordPrefabInstancePropertyModifications(mon);
    }

    static void AddBreathing(PatientVitals p)
    {
        var existing = p.GetComponentInChildren<PatientBreathing>(true);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        var go = new GameObject("Breathing");
        go.transform.SetParent(p.transform, false);
        go.transform.localPosition = new Vector3(0, 0.2f, 0.58f);   // at the mouth
        var b = go.AddComponent<PatientBreathing>();
        b.patient = p;
        b.audioSource = AddAudio(go, spatial: true);
        b.audioSource.minDistance = 0.3f; b.audioSource.maxDistance = 3f;
        b.breathClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{EnvAudioDir}/Breath.wav");
        b.chest = p.transform.Find("Body/Torso");
    }

    static void SetRoomStatic(GameObject go)
    {
        const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                        StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                                        StaticEditorFlags.ReflectionProbeStatic;
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
    }
}
