// Import settings for the Trauma Bay FBX files in Assets/Models/TraumaBay.
// Applied automatically the first time Unity imports each file (no .meta yet), so later tweaks made
// in the Inspector are kept. SanaModelImportSettings.Validate reports any file that has drifted.
using UnityEditor;
using UnityEngine;

public class SanaModelImportSettings : AssetPostprocessor
{
    public struct ExpectedModel
    {
        public string name;
        public float height;            // Unity Y (metres)
        public Vector2 footprint;       // Unity X and Z in either order (metres)
        public string[] requiredNodes;  // empties placed in Blender
        public int budget;
    }

    // Sizes come from Tools/Blender/Sana/Source/model_report.json (Blender Z becomes Unity Y).
    public static readonly ExpectedModel[] Models =
    {
        new ExpectedModel { name = "Forceps", height = 0.0085f, footprint = new Vector2(0.0146f, 0.1400f),
            requiredNodes = new[] { "Grip", "Tip", "Hinge", "Forceps_ArmL", "Forceps_ArmR" }, budget = SanaBuildUtil.InstrumentTriangleBudget },
        new ExpectedModel { name = "CottonBall", height = 0.0212f, footprint = new Vector2(0.0247f, 0.0250f),
            requiredNodes = new string[0], budget = SanaBuildUtil.InstrumentTriangleBudget },
        new ExpectedModel { name = "Gloves", height = 0.0400f, footprint = new Vector2(0.1474f, 0.2392f),
            requiredNodes = new[] { "Glove_L", "Glove_R" }, budget = SanaBuildUtil.InstrumentTriangleBudget },
        new ExpectedModel { name = "Bandage", height = 0.0035f, footprint = new Vector2(0.1000f, 0.0750f),
            requiredNodes = new[] { "Contact", "Bandage_Pad" }, budget = SanaBuildUtil.InstrumentTriangleBudget },
        new ExpectedModel { name = "PyodineBowl", height = 0.0515f, footprint = new Vector2(0.1280f, 0.1280f),
            requiredNodes = new[] { "DipPoint", "Bowl_Liquid" }, budget = SanaBuildUtil.InstrumentTriangleBudget },
        new ExpectedModel { name = "WasteBin", height = 0.4250f, footprint = new Vector2(0.3300f, 0.3600f),
            requiredNodes = new[] { "DisposalPoint" }, budget = SanaBuildUtil.FurnitureTriangleBudget },
    };

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(SanaPaths.ModelDir + "/")) return;
        if (!assetImporter.importSettingsMissing) return;
        Apply((ModelImporter)assetImporter);
    }

    public static void Apply(ModelImporter mi)
    {
        mi.globalScale = 1f;
        mi.useFileScale = true;                       // Blender exports FBX unit scale; 1 unit = 1 m
        mi.preserveHierarchy = true;                  // keep the Blender objects and empties as children
        mi.materialImportMode = ModelImporterMaterialImportMode.None;   // builders assign URP materials
        mi.importAnimation = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importVisibility = false;
        mi.importBlendShapes = false;
        mi.addCollider = false;                       // builders add simple colliders
        mi.isReadable = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.generateSecondaryUV = true;                // lightmap UVs for baked lighting
        mi.meshCompression = ModelImporterMeshCompression.Off;
    }

    /// <summary>Checks import settings, size, named nodes and triangle count of every Trauma Bay model.</summary>
    public static void Validate(SanaReport report)
    {
        report.Section("Models (Assets/Models/TraumaBay)");
        foreach (var e in Models)
        {
            string path = SanaPaths.Model(e.name);
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!report.Check(mi != null && model != null, $"{path} imported")) continue;

            report.Check(Mathf.Approximately(mi.globalScale, 1f) && mi.useFileScale, $"{e.name}: scale factor 1 with file scale");
            report.Check(mi.materialImportMode == ModelImporterMaterialImportMode.None, $"{e.name}: FBX materials not imported");
            if (!mi.preserveHierarchy) report.Warn($"{e.name}: Preserve Hierarchy is off; named nodes may move to the root");

            var b = SanaBuildUtil.BoundsWithRootTransform(model.transform);
            var size = b.size;
            bool heightOk = Near(size.y, e.height);
            bool footprintOk = (Near(size.x, e.footprint.x) && Near(size.z, e.footprint.y)) ||
                               (Near(size.x, e.footprint.y) && Near(size.z, e.footprint.x));
            report.Check(heightOk && footprintOk,
                $"{e.name}: size {size.x:0.0000} x {size.y:0.0000} x {size.z:0.0000} m " +
                $"(expected height {e.height:0.0000}, footprint {e.footprint.x:0.0000} x {e.footprint.y:0.0000}); " +
                "a 100x or rotated result means the FBX scale or axis import is wrong");

            foreach (var node in e.requiredNodes)
                report.Check(SanaBuildUtil.FindDeep(model.transform, node) != null, $"{e.name}: has node '{node}'");

            int tris = SanaBuildUtil.CountTriangles(model);
            report.Check(tris > 0 && tris < e.budget, $"{e.name}: {tris} triangles (budget under {e.budget})");
        }
    }

    static bool Near(float actual, float expected) => Mathf.Abs(actual - expected) <= expected * 0.10f + 0.001f;
}
