// Builds Maheen's rooms: the Triage Bay (4 beds, one PatientAvatar per bed with its own vitals profile,
// a bedside box per patient, and an instrument trolley) and the corridor to Sana's Trauma Bay.
// Re-running it rebuilds the generated groups inside ER_TriageBay and ER_Corridor and writes materials
// to Assets/Materials/Maheen. It never touches another owner's scene or prefab.
// Menu: Tools > ER Responder > Maheen > 5/6/7
using System.IO;
using System.Linq;
using ERResponder.Patients;
using ERResponder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Shared world layout (metres). The rig in ER_Persistent starts at the origin, so the origin is
/// inside the Triage Bay. The door is in the Triage Bay's +Z wall, the corridor runs along +Z, and
/// it ends at the Trauma Bay door (Sana's room, origin (0, 0, 6), inner 4 x 4 m, door in its -Z wall).
/// </summary>
public static class MaheenLayout
{
    // Triage Bay, inner size, centred on TriageCenter.
    public static readonly Vector3 TriageCenter = new Vector3(0f, 0f, -1.1f);
    public const float TriageWidthX = 5.4f;
    public const float TriageDepthZ = 4.6f;          // inner z from -3.4 to 1.2
    public const float WallHeight = 2.6f;            // same as the Trauma Bay
    public const float WallThickness = 0.1f;
    public const float DoorWidth = 1.2f;
    public const float DoorHeight = 2.1f;

    // Corridor: from the Triage Bay door to the Trauma Bay door.
    public static float CorridorStartZ => TriageCenter.z + TriageDepthZ / 2f + WallThickness;   // 1.3
    public const float CorridorEndZ = 3.9f;                                                    // Trauma Bay door wall
    public const float CorridorWidthX = 1.6f;

    // Beds: two along each side wall, head against the wall. Pivot at the floor, under the bed's centre.
    public const float BedLength = 2.0f;
    public const float BedWidth = 0.9f;
    public const float MattressTop = 0.80f;          // README: beds about 0.8 m
    public static readonly float BedCenterX = TriageWidthX / 2f - BedLength / 2f - 0.1f;      // 1.6, leaves a 1.2 m aisle
    public static readonly float[] BedZ = { -0.4f, -2.3f };

    // Trolley at the far end of the aisle, facing the door.
    public static readonly Vector3 TrolleyPosition = new Vector3(0f, 0f, -2.9f);
    public const float TrolleyTop = 0.80f;

    // Where the user may teleport (world x/z rectangles). Each stays 0.3 m clear of walls, beds, trolley, sink
    // cabinet (which has no collider) and the tutorial stand
    // (one strip is closer to the cabinet, see below); the floor itself runs under them, so it is solid but not a teleport target.
    public static readonly Rect[] TriageTeleportAreas =
    {
        new Rect(-0.30f, -2.30f, 0.60f, 2.66f),   // aisle between the beds
        new Rect(-0.60f, 0.36f, 1.65f, 0.54f),    // inside the door and beside Patient 2, up to the sink cabinet
        new Rect(1.05f, 0.36f, 0.65f, 0.10f),     // beside Patient 2's chest, to reach the eyes: only 0.14 m from the cabinet
        new Rect(-2.40f, 0.50f, 0.56f, 0.40f),    // beside Patient 1's head
        new Rect(-0.30f, 0.90f, 0.60f, 0.35f),    // through the door
    };
    public static readonly Rect[] CorridorTeleportAreas =
    {
        new Rect(-0.30f, 1.25f, 0.60f, 0.35f),    // Triage Bay door
        new Rect(-0.50f, 1.60f, 1.00f, 2.00f),    // corridor
        new Rect(-0.30f, 3.60f, 0.60f, 0.35f),    // Trauma Bay door
    };
    public const int TeleportInteractionLayer = 31;   // "Teleport": the only layer the rig's Teleport Interactor uses
}

public static class MaheenRoomsBuilder
{
    const string TriageScene = "Assets/Scenes/ER_TriageBay.unity";
    const string CorridorScene = "Assets/Scenes/ER_Corridor.unity";
    const string TriageRoot = "TriageBay_Root";
    const string CorridorRoot = "Corridor_Root";
    const string MatDir = "Assets/Materials/Maheen";

    const string PatientPrefab = "Assets/Prefabs/Patients/PatientAvatar.prefab";       // Ayesha's, used as-is
    const string ProfileDir = "Assets/Data/Patients";                                  // Ayesha's, used as-is
    const string BedsideBoxPrefab = "Assets/UI/BedsideUIBox.prefab";                   // Musab's, used as-is
    const string BPMachinePrefab = "Assets/Prefabs/Instruments/BPMachine/BPMachine.prefab";
    const string StethoscopePrefab = "Assets/Prefabs/Instruments/Stethoscope/Stethoscope.prefab";
    const string PenlightPrefab = "Assets/Prefabs/Instruments/Penlight/Penlight.prefab";
    const string TagRackPrefab = "Assets/Prefabs/Instruments/TriageTags/TriageTagRack.prefab";

    // Bed order: front-left, front-right, back-left, back-right (front = nearest the door).
    static readonly string[] Profiles = { "Patient_P1", "Patient_P2", "Patient_P3", "Patient_P4" };
    static readonly string[] GeneratedGroups = { "Environment", "Props", "Lighting", "Patients" };

    // ---------------------------------------------------------------- menu

    [MenuItem("Tools/ER Responder/Maheen/5. Build ER_TriageBay")]
    public static void BuildTriageBayMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildTriageBay();
    }

    [MenuItem("Tools/ER Responder/Maheen/6. Build ER_Corridor")]
    public static void BuildCorridorMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildCorridor();
    }

    [MenuItem("Tools/ER Responder/Maheen/7. Build Both Rooms")]
    public static void BuildRoomsMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildTriageBay();
        BuildCorridor();
    }

    // Batch entry point: Unity.exe -batchmode -projectPath . -executeMethod MaheenRoomsBuilder.BuildRoomsBatch -quit
    public static void BuildRoomsBatch()
    {
        BuildTriageBay();
        BuildCorridor();
    }

    // ---------------------------------------------------------------- Triage Bay

    public static void BuildTriageBay()
    {
        var (scene, root) = OpenRoom(TriageScene, TriageRoot);
        if (root == null) return;
        var env = Group("Environment", root);
        var props = Group("Props", root);
        var lighting = Group("Lighting", root);
        var patients = Group("Patients", root);

        // Room shell, door in the +Z wall.
        var shell = Group("Shell", env);
        shell.localPosition = MaheenLayout.TriageCenter;
        BuildRoomShell(shell, MaheenLayout.TriageWidthX, MaheenLayout.TriageDepthZ, doorNorth: true, doorSouth: false);
        BuildTeleportArea(shell, MaheenLayout.TriageTeleportAreas);
        SetStatic(shell.gameObject);

        // Beds, patients and bedside boxes.
        var patientPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PatientPrefab);
        var boxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BedsideBoxPrefab);
        if (patientPrefab == null) Debug.LogError($"[MaheenRoomsBuilder] {PatientPrefab} missing. Pull main, or run Tools > ER Responder > Ayesha > Build All.");
        if (boxPrefab == null) Debug.LogWarning($"[MaheenRoomsBuilder] {BedsideBoxPrefab} missing; beds will have no bedside box.");

        var beds = Group("Beds", props);
        int n = 0;
        foreach (float z in MaheenLayout.BedZ)
        foreach (float side in new[] { -1f, 1f })   // -1 = left (-X) wall, +1 = right (+X) wall
        {
            int i = n++;
            // Head of the bed (+Z in bed space) against the side wall.
            var bed = BuildBed($"Bed_{i + 1}", beds, new Vector3(MaheenLayout.BedCenterX * side, 0f, z), side > 0 ? 90f : -90f);

            var profile = AssetDatabase.LoadAssetAtPath<PatientVitalsProfile>($"{ProfileDir}/{Profiles[i]}.asset");
            if (profile == null) Debug.LogError($"[MaheenRoomsBuilder] Profile {Profiles[i]} missing in {ProfileDir}");
            if (patientPrefab == null) continue;

            var patient = (GameObject)PrefabUtility.InstantiatePrefab(patientPrefab, patients);
            patient.name = profile != null ? profile.displayName : $"Patient {i + 1}";
            // PatientAvatar's root goes on the mattress surface, head toward its +Z.
            patient.transform.SetPositionAndRotation(bed.TransformPoint(new Vector3(0f, MaheenLayout.MattressTop, 0f)), bed.rotation);
            var vitals = patient.GetComponent<PatientVitals>();
            vitals.profile = profile;
            EditorUtility.SetDirty(vitals);
            PrefabUtility.RecordPrefabInstancePropertyModifications(vitals);

            if (boxPrefab != null) AddBedsideBox(boxPrefab, props, patient, side, z);
        }

        BuildTrolley(props);
        BuildLighting(lighting, MaheenLayout.TriageCenter, MaheenLayout.TriageWidthX, MaheenLayout.TriageDepthZ,
            new[] { new Vector3(-1.4f, 0f, -0.4f), new Vector3(1.4f, 0f, -0.4f), new Vector3(-1.4f, 0f, -2.3f), new Vector3(1.4f, 0f, -2.3f) });

        Save(scene);
        Debug.Log($"[MaheenRoomsBuilder] ER_TriageBay built: 4 beds with patients P1-P4, trolley, {MaheenLayout.TriageWidthX} x {MaheenLayout.TriageDepthZ} m room.");
    }

    static Transform BuildBed(string name, Transform parent, Vector3 pos, float yaw)
    {
        var frame = Mat("BedFrame", new Color(0.70f, 0.72f, 0.75f), 0.5f);
        var mattress = Mat("Mattress", new Color(0.90f, 0.91f, 0.92f), 0.1f);
        var pillow = Mat("Pillow", new Color(0.96f, 0.96f, 0.97f), 0.1f);

        var bed = new GameObject(name).transform;
        bed.SetParent(parent, false);
        bed.localPosition = pos;
        bed.localRotation = Quaternion.Euler(0f, yaw, 0f);
        float l = MaheenLayout.BedLength, w = MaheenLayout.BedWidth, top = MaheenLayout.MattressTop;
        Shape(PrimitiveType.Cube, "Frame", bed, new Vector3(0f, 0.35f, 0f), new Vector3(w, 0.6f, l), frame, solid: true);
        Shape(PrimitiveType.Cube, "Mattress", bed, new Vector3(0f, top - 0.08f, 0f), new Vector3(w - 0.02f, 0.16f, l - 0.02f), mattress, solid: true);
        Shape(PrimitiveType.Cube, "Headboard", bed, new Vector3(0f, top + 0.1f, l / 2f - 0.02f), new Vector3(w, 0.5f, 0.04f), frame, solid: true);
        Shape(PrimitiveType.Cube, "Pillow", bed, new Vector3(0f, top + 0.02f, 0.78f), new Vector3(0.5f, 0.04f, 0.3f), pillow);
        SetStatic(bed.gameObject);
        return bed;
    }

    static void AddBedsideBox(GameObject boxPrefab, Transform parent, GameObject patient, float side, float z)
    {
        var box = (GameObject)PrefabUtility.InstantiatePrefab(boxPrefab, parent);
        box.name = $"BedsideUIBox ({patient.name})";
        // On the wall above the bed head, facing the aisle. Groups sit at the origin, so local = world.
        var rt = box.transform as RectTransform;
        var pos = new Vector3((MaheenLayout.TriageWidthX / 2f - 0.05f) * side, 1.45f, z);
        var rot = Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f);
        if (rt != null) { rt.anchoredPosition3D = pos; rt.localRotation = rot; PrefabUtility.RecordPrefabInstancePropertyModifications(rt); }
        else box.transform.SetLocalPositionAndRotation(pos, rot);

        var uiBox = box.GetComponentInChildren<BedsideUIBox>(true);
        var binder = box.GetComponentInChildren<BedsideUIBinder>(true);
        if (binder == null) binder = box.AddComponent<BedsideUIBinder>();
        binder.box = uiBox;
        binder.patientRoot = patient.transform;
        binder.patientName = patient.name;
        EditorUtility.SetDirty(binder);
    }

    static void BuildTrolley(Transform props)
    {
        var steel = Mat("Trolley", new Color(0.62f, 0.64f, 0.67f), 0.6f);
        var trolley = new GameObject("InstrumentTrolley").transform;
        trolley.SetParent(props, false);
        trolley.localPosition = MaheenLayout.TrolleyPosition;
        float top = MaheenLayout.TrolleyTop;
        Shape(PrimitiveType.Cube, "Top", trolley, new Vector3(0f, top - 0.02f, 0f), new Vector3(0.6f, 0.04f, 0.6f), steel, solid: true);
        Shape(PrimitiveType.Cube, "Leg", trolley, new Vector3(0f, (top - 0.04f) / 2f, 0f), new Vector3(0.06f, top - 0.04f, 0.06f), steel, solid: true);
        Shape(PrimitiveType.Cube, "Base", trolley, new Vector3(0f, 0.03f, 0f), new Vector3(0.4f, 0.06f, 0.4f), steel, solid: true);
        SetStatic(trolley.gameObject);

        // Same arrangement as Test_Ayesha: BP machine and tag rack at the back, small tools at the front (+Z, toward the door).
        var items = Group("TrolleyItems", props);
        Place(BPMachinePrefab, items, trolley, new Vector3(-0.08f, top + 0.17f, -0.15f), 180f);
        Place(TagRackPrefab, items, trolley, new Vector3(0.13f, top, -0.22f), 0f);
        Place(StethoscopePrefab, items, trolley, new Vector3(0.15f, top + 0.015f, 0.11f), 0f);
        Place(PenlightPrefab, items, trolley, new Vector3(-0.08f, top + 0.012f, 0.22f), 90f);

        // The oximeter prefab is generated, not committed, so build it if this laptop doesn't have it yet.
        if (AssetDatabase.LoadAssetAtPath<GameObject>(OximeterBuilder.PrefabPath) == null) OximeterBuilder.BuildPrefab();
        Place(OximeterBuilder.PrefabPath, items, trolley, new Vector3(-0.22f, top + 0.025f, 0.08f), 0f);
    }

    static void Place(string prefabPath, Transform parent, Transform trolley, Vector3 onTrolley, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning($"[MaheenRoomsBuilder] Missing prefab {prefabPath}; skipped."); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.SetPositionAndRotation(trolley.TransformPoint(onTrolley), trolley.rotation * Quaternion.Euler(0f, yaw, 0f));
    }

    // ---------------------------------------------------------------- Corridor

    public static void BuildCorridor()
    {
        var (scene, root) = OpenRoom(CorridorScene, CorridorRoot);
        if (root == null) return;
        var env = Group("Environment", root);
        Group("Props", root);
        var lighting = Group("Lighting", root);
        Group("Patients", root);

        float start = MaheenLayout.CorridorStartZ, end = MaheenLayout.CorridorEndZ;
        float length = end - start, w = MaheenLayout.CorridorWidthX;
        float h = MaheenLayout.WallHeight, t = MaheenLayout.WallThickness;
        var center = new Vector3(0f, 0f, (start + end) / 2f);

        var shell = Group("Shell", env);
        shell.localPosition = center;
        var floorMat = Mat("Floor", new Color(0.62f, 0.66f, 0.66f), 0.25f);
        var wallMat = Mat("Wall", new Color(0.88f, 0.91f, 0.92f), 0.1f);
        var stripe = Mat("GuideStripe", new Color(0.20f, 0.55f, 0.85f), 0.2f);
        // Floor runs 5 cm into each doorway so there is no gap at the thresholds.
        Shape(PrimitiveType.Cube, "Floor", shell, new Vector3(0f, -0.05f, 0f), new Vector3(w + 2 * t, 0.1f, length + 0.1f), floorMat, solid: true);
        BuildTeleportArea(shell, MaheenLayout.CorridorTeleportAreas);
        Shape(PrimitiveType.Cube, "Wall_West", shell, new Vector3(-w / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, length), wallMat, solid: true);
        Shape(PrimitiveType.Cube, "Wall_East", shell, new Vector3(w / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, length), wallMat, solid: true);
        Shape(PrimitiveType.Cube, "Ceiling", shell, new Vector3(0f, h + 0.05f, 0f), new Vector3(w + 2 * t, 0.1f, length), wallMat, solid: true);
        // Blue floor line leading to the Trauma Bay.
        Shape(PrimitiveType.Cube, "GuideStripe", shell, new Vector3(0f, 0.002f, 0f), new Vector3(0.08f, 0.004f, length - 0.2f), stripe);
        SetStatic(shell.gameObject);

        BuildLighting(lighting, center, w, length, new[] { new Vector3(0f, 0f, center.z) });
        Save(scene);
        Debug.Log($"[MaheenRoomsBuilder] ER_Corridor built: z {start:0.##} to {end:0.##}, {w} m wide.");
    }

    // ---------------------------------------------------------------- shared

    static (Scene scene, Transform root) OpenRoom(string path, string rootName)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var rootGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName);
        if (rootGo == null) rootGo = new GameObject(rootName);
        rootGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        rootGo.transform.localScale = Vector3.one;
        foreach (var g in GeneratedGroups)
        {
            var existing = rootGo.transform.Find(g);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
        }
        return (scene, rootGo.transform);
    }

    static void BuildRoomShell(Transform parent, float w, float d, bool doorNorth, bool doorSouth)
    {
        float h = MaheenLayout.WallHeight, t = MaheenLayout.WallThickness;
        var floorMat = Mat("Floor", new Color(0.62f, 0.66f, 0.66f), 0.25f);
        var wallMat = Mat("Wall", new Color(0.88f, 0.91f, 0.92f), 0.1f);

        Shape(PrimitiveType.Cube, "Floor", parent, new Vector3(0f, -0.05f, 0f), new Vector3(w + 2 * t, 0.1f, d + 2 * t), floorMat, solid: true);
        Shape(PrimitiveType.Cube, "Ceiling", parent, new Vector3(0f, h + 0.05f, 0f), new Vector3(w + 2 * t, 0.1f, d + 2 * t), wallMat, solid: true);
        Shape(PrimitiveType.Cube, "Wall_West", parent, new Vector3(-w / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, d), wallMat, solid: true);
        Shape(PrimitiveType.Cube, "Wall_East", parent, new Vector3(w / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, d), wallMat, solid: true);
        EndWall(parent, "North", d / 2f + t / 2f, w, doorNorth, wallMat);
        EndWall(parent, "South", -d / 2f - t / 2f, w, doorSouth, wallMat);
    }

    /// <summary>Teleport targets: thin invisible boxes 2 mm above the solid floor, only where a person fits.</summary>
    static void BuildTeleportArea(Transform shell, Rect[] areas)
    {
        var go = new GameObject("TeleportArea");
        go.transform.SetParent(shell, false);
        foreach (var r in areas)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = shell.InverseTransformPoint(new Vector3(r.center.x, 0.001f, r.center.y));
            box.size = new Vector3(r.width, 0.002f, r.height);
        }
        var area = go.AddComponent<TeleportationArea>();   // uses every collider on this object
        area.interactionLayers = 1 << MaheenLayout.TeleportInteractionLayer;
    }

    static void EndWall(Transform parent, string name, float z, float w, bool door, Material mat)
    {
        float h = MaheenLayout.WallHeight, t = MaheenLayout.WallThickness;
        float full = w + 2 * t;
        if (!door)
        {
            Shape(PrimitiveType.Cube, $"Wall_{name}", parent, new Vector3(0f, h / 2f, z), new Vector3(full, h, t), mat, solid: true);
            return;
        }
        float dw = MaheenLayout.DoorWidth, dh = MaheenLayout.DoorHeight;
        float side = (full - dw) / 2f;
        Shape(PrimitiveType.Cube, $"Wall_{name}_Left", parent, new Vector3(-(dw / 2f + side / 2f), h / 2f, z), new Vector3(side, h, t), mat, solid: true);
        Shape(PrimitiveType.Cube, $"Wall_{name}_Right", parent, new Vector3(dw / 2f + side / 2f, h / 2f, z), new Vector3(side, h, t), mat, solid: true);
        Shape(PrimitiveType.Cube, $"Door_{name}_Lintel", parent, new Vector3(0f, (dh + h) / 2f, z), new Vector3(dw, h - dh, t), mat, solid: true);
    }

    static void BuildLighting(Transform lighting, Vector3 center, float w, float d, Vector3[] lightSpots)
    {
        // Project rule: baked lights only (the one real-time light lives in ER_Persistent), no shadows.
        var lights = Group("RoomLights", lighting);
        for (int i = 0; i < lightSpots.Length; i++)
        {
            var go = new GameObject($"CeilingLight_{i + 1}", typeof(Light));
            go.transform.SetParent(lights, false);
            go.transform.localPosition = new Vector3(lightSpots[i].x, MaheenLayout.WallHeight - 0.15f, lightSpots[i].z);
            var light = go.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = 4f;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        // Light probes on a ~1.5 m grid so moving instruments and patients pick up the baked light.
        var probes = Group("LightProbes", lighting).gameObject.AddComponent<LightProbeGroup>();
        var positions = new System.Collections.Generic.List<Vector3>();
        int nx = Mathf.Max(2, Mathf.CeilToInt(w / 1.5f) + 1), nz = Mathf.Max(2, Mathf.CeilToInt(d / 1.5f) + 1);
        for (int ix = 0; ix < nx; ix++)
        for (int iz = 0; iz < nz; iz++)
        foreach (float y in new[] { 0.3f, 1.2f, 2.2f })
            positions.Add(new Vector3(center.x - w / 2f + 0.2f + ix * (w - 0.4f) / (nx - 1), y, center.z - d / 2f + 0.2f + iz * (d - 0.4f) / (nz - 1)));
        probes.probePositions = positions.ToArray();
    }

    static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    static Transform Group(string name, Transform parent)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing;
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static void SetStatic(GameObject go)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
    }

    static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool solid = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    static Material Mat(string name, Color color, float smoothness)
    {
        Directory.CreateDirectory(MatDir);
        string path = $"{MatDir}/Room{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }
}
