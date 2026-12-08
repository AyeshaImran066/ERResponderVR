// Lighting and occlusion bakes for the three rooms (Maheen's week 3-4 tasks).
// Tools > ER Responder > Finish > 2. Bake Lighting   (CPU progressive lightmapper, a few minutes)
// Tools > ER Responder > Finish > 3. Bake Occlusion
// Re-run both after any room is rebuilt or its static geometry changes.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class AyeshaBuilder
{
    static readonly string[] RoomScenePaths =
    {
        "Assets/Scenes/ER_TriageBay.unity", "Assets/Scenes/ER_Corridor.unity", "Assets/Scenes/ER_TraumaBay.unity",
    };
    const string LightingSettingsPath = "Assets/Settings/ERRoomsLighting.lighting";

    [MenuItem("Tools/ER Responder/Finish/2. Bake Lighting")]
    public static void BakeLighting()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BakeLightingBatch();
    }

    public static void BakeLightingBatch()
    {
        var settings = RoomLightingSettings();

        // Every room uses the same settings asset, then the rooms are baked together so light
        // leaking through the doors and the probes match across scene boundaries.
        foreach (var path in RoomScenePaths)
        {
            var s = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Lightmapping.lightingSettings = settings;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.33f, 0.35f);
            EditorSceneManager.MarkSceneDirty(s);
            EditorSceneManager.SaveScene(s);
        }

        // Open the rooms together, bake, then save so each scene keeps its reference to the baked data.
        EditorSceneManager.OpenScene(RoomScenePaths[0], OpenSceneMode.Single);
        for (int i = 1; i < RoomScenePaths.Length; i++) EditorSceneManager.OpenScene(RoomScenePaths[i], OpenSceneMode.Additive);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        bool ok = Lightmapping.Bake();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"[Bake] Lighting {(ok ? "done" : "FAILED")} in {watch.Elapsed.TotalSeconds:F0} s");
        foreach (var dir in RoomScenePaths.Select(p => p.Replace(".unity", "")))
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir))
                    Debug.Log($"[Bake]   {f.Replace('\\', '/')} {new FileInfo(f).Length / 1024} KB");
    }

    static LightingSettings RoomLightingSettings()
    {
        var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
        if (s == null)
        {
            s = new LightingSettings { name = "ERRoomsLighting" };
            AssetDatabase.CreateAsset(s, LightingSettingsPath);
        }
        // Small rooms on laptops: low texel density, CPU lightmapper, no realtime GI.
        s.bakedGI = true;
        s.realtimeGI = false;
        s.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
        s.mixedBakeMode = MixedLightingMode.IndirectOnly;
        s.lightmapResolution = 10f;          // texels per metre
        s.lightmapPadding = 2;
        s.lightmapMaxSize = 1024;
        s.directSampleCount = 32;
        s.indirectSampleCount = 512;
        s.environmentSampleCount = 64;
        s.maxBounces = 2;
        s.lightmapCompression = LightmapCompression.NormalQuality;
        s.directionalityMode = LightmapsMode.NonDirectional;   // half the lightmap memory
        s.ao = true;
        s.aoMaxDistance = 0.5f;
        s.filteringMode = LightingSettings.FilterMode.Auto;
        EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets();
        return s;
    }

    [MenuItem("Tools/ER Responder/Finish/3. Bake Occlusion")]
    public static void BakeOcclusion()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BakeOcclusionBatch();
    }

    /// <summary>
    /// Bakes occlusion with ER_Persistent active and all rooms open, which is exactly how the scenes
    /// are loaded at runtime. Unity stores the multi-scene data with the active scene (ER_Persistent).
    /// </summary>
    public static void BakeOcclusionBatch()
    {
        var persistent = EditorSceneManager.OpenScene(PersistentScene, OpenSceneMode.Single);
        foreach (var path in RoomScenePaths) EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(persistent);

        StaticOcclusionCulling.smallestOccluder = 0.4f;
        StaticOcclusionCulling.smallestHole = 0.2f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        bool ok = StaticOcclusionCulling.Compute();
        Debug.Log($"[Bake] Occlusion {(ok ? "done" : "FAILED")} in {watch.Elapsed.TotalSeconds:F0} s, data size {StaticOcclusionCulling.umbraDataSize / 1024} KB");
        EditorSceneManager.SaveOpenScenes();
    }
}
