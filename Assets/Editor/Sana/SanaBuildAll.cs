// One-click build and validation for Sana's Trauma Bay work (Week 1 assets, Week 2 interactions,
// Week 3 disposal, dressing, procedure flow, SessionSettings and the ending screen).
//
// In the Editor:  Tools > ER Responder > Sana > 0. Build All (Trauma Bay)
//                 Tools > ER Responder > Sana > Validate Only (no rebuild)
// From the command line (Unity 6000.3.24f1 only, with the project closed in the Editor):
//   Unity.exe -batchmode -projectPath <repo> -executeMethod SanaBuildAll.BuildAllBatch -logFile Logs/SanaBatch.log -quit
//   (exit code 0 = every check passed, 1 = at least one error; details in Logs/SanaBuildReport.txt)
//
// Order: model import check -> environment prefabs -> instrument prefabs -> ER_TraumaBay -> Test_Sana.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SanaBuildAll
{
    [MenuItem("Tools/ER Responder/Sana/0. Build All (Trauma Bay)", priority = 0)]
    public static void BuildAllMenu() => Run();

    [MenuItem("Tools/ER Responder/Sana/Validate Only (no rebuild)", priority = 20)]
    public static void ValidateMenu()
    {
        var report = new SanaReport("Validate Trauma Bay (no rebuild)");
        SanaModelImportSettings.Validate(report);
        TraumaBayPropsBuilder.Validate(report);
        TraumaBayInstrumentBuilder.Validate(report);
        ValidateSceneFile(SanaPaths.TraumaBayScene, false, report);
        ValidateSceneFile(SanaPaths.TestScene, true, report);
        report.Finish();
    }

    /// <summary>Re-applies the Trauma Bay import settings to every FBX (use if the .meta files were lost or edited).</summary>
    [MenuItem("Tools/ER Responder/Sana/Reapply Model Import Settings", priority = 21)]
    public static void ReapplyImportSettings()
    {
        foreach (var e in SanaModelImportSettings.Models)
        {
            if (AssetImporter.GetAtPath(SanaPaths.Model(e.name)) is ModelImporter mi)
            {
                SanaModelImportSettings.Apply(mi);
                mi.SaveAndReimport();
            }
            else Debug.LogError($"[Sana] Model not found: {SanaPaths.Model(e.name)}");
        }
    }

    public static bool Run()
    {
        var report = new SanaReport("Build All (Trauma Bay)");
        try
        {
            SanaModelImportSettings.Validate(report);
            if (report.ok) TraumaBayPropsBuilder.BuildAll(report);
            if (report.ok) TraumaBayInstrumentBuilder.BuildAll(report);
            if (report.ok) TraumaBaySceneBuilder.Build(report);
            if (report.ok) SanaTestSceneBuilder.Build(report);
            if (!report.ok) report.Warn("Stopped at the first failing step; the steps after it were skipped");
        }
        catch (System.Exception ex)
        {
            report.Error("Exception: " + ex);
        }
        report.Finish();
        return report.ok;
    }

    public static void BuildAllBatch()
    {
        bool ok = Run();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void ValidateSceneFile(string path, bool isTestScene, SanaReport report)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
        {
            report.Error($"{path} does not exist yet; run Build All");
            return;
        }
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        bool openedHere = !scene.isLoaded;
        if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        TraumaBaySceneBuilder.ValidateScene(scene, isTestScene, report);
        if (openedHere) EditorSceneManager.CloseScene(scene, true);   // closed without saving
    }
}
