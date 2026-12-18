// Paths, ownership guard and room layout for Sana's Trauma Bay builders.
// Everything the Sana builders write goes through SanaPaths.AssertOwned, so a typo can never
// overwrite Ayesha's, Maheen's or Musab's files.
using System;
using System.Linq;
using UnityEngine;

public static class SanaPaths
{
    // ------------------------------------------------------------ Sana's files (written by the builders)
    public const string ModelDir = "Assets/Models/TraumaBay";             // FBX from Tools/Blender/Sana (read only here)
    public const string MaterialDir = "Assets/Materials/TraumaBay";
    public const string EnvironmentPrefabDir = "Assets/Prefabs/Environment/TraumaBay";
    public const string InstrumentPrefabRoot = "Assets/Prefabs/Instruments";
    public const string TraumaBayScene = "Assets/Scenes/ER_TraumaBay.unity";
    public const string TestScene = "Assets/Scenes/Test/Test_Sana.unity";
    // Week 3: session configuration (SessionSettings ScriptableObject; runtime results are never saved as assets).
    public const string SessionDataDir = "Assets/Data/Session";
    public const string SessionSettingsAsset = SessionDataDir + "/SessionSettings.asset";

    /// <summary>GUID of ER_TraumaBay.unity as committed on main. Build Settings refer to the scene by this GUID.</summary>
    public const string TraumaBaySceneGuid = "df686bff5609be84081b8185ac24888d";

    /// <summary>Plain-text build report (the Logs folder is git-ignored).</summary>
    public const string ReportPath = "Logs/SanaBuildReport.txt";

    public static readonly string[] InstrumentNames = { "Forceps", "CottonBall", "Gloves", "Bandage" };
    public static readonly string[] EnvironmentNames = { "HospitalBed", "MedicalTrolley", "WasteBin", "PyodineBowl", "WoundSite" };

    public static string Model(string name) => $"{ModelDir}/{name}.fbx";
    public static string InstrumentPrefab(string name) => $"{InstrumentPrefabRoot}/{name}/{name}.prefab";
    public static string EnvironmentPrefab(string name) => $"{EnvironmentPrefabDir}/{name}.prefab";
    public static string Material(string name) => $"{MaterialDir}/{name}.mat";

    // ------------------------------------------------------------ shared assets (read only, never written)
    const string XRI = "Assets/Samples/XR Interaction Toolkit/3.3.2";
    public const string RigOriginPrefab = XRI + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    public const string SimulatorPrefab = XRI + "/XR Device Simulator/XR Device Simulator.prefab";
    public const string LeftHandPrefab = "Assets/Prefabs/Rig/Left Virtual Hand.prefab";
    public const string RightHandPrefab = "Assets/Prefabs/Rig/Right Virtual Hand.prefab";
    // Musab's instrument sounds, reused for the same cues (snap = correct step, buzz = wrong step).
    public const string SnapClip = "Assets/Audio/Instruments/Snap.wav";
    public const string WrongClip = "Assets/Audio/Instruments/WrongBuzz.wav";
    // Ayesha's patient profile used as the provisional Trauma Bay patient ("deep cut on the forearm").
    public const string TraumaPatientProfile = "Assets/Data/Patients/Patient_P1.asset";

    /// <summary>Throws unless <paramref name="assetPath"/> is one of Sana's own files or folders.</summary>
    public static void AssertOwned(string assetPath)
    {
        string p = assetPath.Replace('\\', '/');
        bool owned =
            p.StartsWith(MaterialDir + "/") ||
            p.StartsWith(EnvironmentPrefabDir + "/") ||
            p.StartsWith(SessionDataDir + "/") ||
            InstrumentNames.Any(n => p.StartsWith($"{InstrumentPrefabRoot}/{n}/")) ||
            p == TraumaBayScene ||
            p == TestScene;
        if (!owned)
            throw new InvalidOperationException(
                $"[Sana] Refusing to write '{assetPath}': it is outside Sana's Trauma Bay folders.");
    }
}

/// <summary>
/// Where things go in the Trauma Bay. All positions are room-local (metres), relative to TraumaBay_Root.
/// The room's door faces -Z, towards the corridor.
/// </summary>
public static class TraumaBayLayout
{
    // PROVISIONAL: (0, 0, 6) is a placeholder until Maheen confirms the shared world layout of
    // ER_TriageBay, ER_Corridor and ER_TraumaBay. Change only these two values, then run
    // Tools > ER Responder > Sana > 3. Build ER_TraumaBay Scene. Nothing else depends on them.
    public static readonly Vector3 RoomOrigin = new Vector3(0f, 0f, 6f);
    public const float RoomYaw = 0f;

    // Room shell (inner size)
    public const float RoomWidthX = 4.0f;
    public const float RoomDepthZ = 4.0f;
    public const float WallHeight = 2.6f;
    public const float WallThickness = 0.1f;
    public const float DoorWidth = 1.2f;
    public const float DoorHeight = 2.1f;

    // Furniture (pivots are at floor level)
    public static readonly Vector3 BedPosition = new Vector3(0f, 0f, 0.6f);      // head of the bed towards +Z
    public const float BedYaw = 0f;
    public static readonly Vector3 TrolleyPosition = new Vector3(1.05f, 0f, -0.20f);
    public const float TrolleyYaw = 0f;
    public static readonly Vector3 BinPosition = new Vector3(1.05f, 0f, 1.30f);
    public const float BinYaw = -90f;                                           // pedal faces the work area

    /// <summary>Where the user stands to treat the patient, facing the bed (-X).</summary>
    public static readonly Vector3 StandPoint = new Vector3(0.75f, 0f, 0.55f);
    public const float StandYaw = -90f;

    /// <summary>
    /// Where the user may teleport (room-local x/z rectangles). Each stays 0.3 m clear of the walls, bed, trolley and
    /// bin, and off the sink unit, so a teleport never ends inside something. The doorway joins the corridor's floor.
    /// </summary>
    public static readonly Rect[] TeleportAreas =
    {
        new Rect(-0.30f, -2.05f, 0.60f, 0.35f),   // through the door
        new Rect(-1.10f, -1.70f, 2.80f, 0.90f),   // in front of the bed and trolley
        new Rect(0.78f, 0.42f, 0.92f, 0.42f),     // beside the patient's right arm, between trolley and bin
    };
    public const int TeleportInteractionLayer = 31;   // "Teleport": the only layer the rig's Teleport Interactor uses

    // Heights (metres)
    public const float BedMattressTop = 0.80f;   // README: beds about 0.8 m
    public const float TrolleyTop = 0.85f;

    // Items on the trolley, trolley-local; y is added to TrolleyTop.
    public static readonly Vector3 BowlOnTrolley = new Vector3(-0.11f, 0f, 0.17f);
    public static readonly Vector3 ForcepsOnTrolley = new Vector3(0.10f, 0f, 0.07f);
    public static readonly Vector3 BandageOnTrolley = new Vector3(-0.11f, 0f, -0.03f);
    public static readonly Vector3 GlovesOnTrolley = new Vector3(0.0f, 0f, -0.20f);
    public const float GlovesYawOnTrolley = 90f;
    // Week 2: wound on the bed, on the side nearest the stand point (room-local; y is the sheet top).
    // PROVISIONAL until a patient model exists in TraumaBay_Root/Patients; then move the WoundSite onto it.
    public static readonly Vector3 WoundPosition = new Vector3(0.22f, 0.811f, 0.45f);
    public const float WoundYaw = 0f;

    public static readonly Vector3[] CottonOnTrolley =
    {
        new Vector3(0.09f, 0f, -0.04f), new Vector3(0.13f, 0f, -0.07f), new Vector3(0.08f, 0f, -0.09f),
    };
}
