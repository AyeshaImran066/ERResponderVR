// One-off project setup used to create ERResponderVR. Safe to re-run; it skips work already done.
// Run from the menu: Tools > ER Responder > ...
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

public static class ProjectBootstrap
{
    static readonly string[] Folders =
    {
        "Assets/Scenes", "Assets/Scenes/Test", "Assets/Prefabs", "Assets/Prefabs/Instruments",
        "Assets/Prefabs/Environment", "Assets/Prefabs/Rig", "Assets/Models", "Assets/Materials",
        "Assets/Scripts", "Assets/Scripts/Rig", "Assets/Audio", "Assets/UI",
    };

    [MenuItem("Tools/ER Responder/1. Configure Project")]
    public static void ConfigureProject()
    {
        // Version control friendly settings
        VersionControlSettings.mode = "Visible Meta Files";
        EditorSettings.serializationMode = SerializationMode.ForceText;

        // Physics fixed timestep 1/90 s
        Time.fixedDeltaTime = 1f / 90f;

        // Folders, each with a short README so git keeps them
        foreach (var f in Folders)
        {
            Directory.CreateDirectory(f);
            var readme = Path.Combine(f, "_README.txt");
            if (!File.Exists(readme))
                File.WriteAllText(readme, FolderNote(f));
        }

        ImportSamples();
        EnableOpenXRForStandalone();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ProjectBootstrap] ConfigureProject done");
    }

    static string FolderNote(string f) => f switch
    {
        "Assets/Scenes" => "One scene per owner: ER_Persistent (Ayesha), ER_TriageBay and ER_Corridor (Maheen), ER_TraumaBay (Sana). Never edit someone else's scene.\n",
        "Assets/Scenes/Test" => "Private test scenes, named Test_<YourName>. Only you edit yours.\n",
        "Assets/Prefabs/Instruments" => "One subfolder per instrument (Oximeter, BPMachine, Penlight, Forceps...). Build in your test scene, then hand over for placement.\n",
        "Assets/Prefabs/Environment" => "Room props: beds, trolleys, curtains, monitors.\n",
        "Assets/Prefabs/Rig" => "XR rig and virtual hands (Ayesha).\n",
        "Assets/Models" => "FBX exported from Blender at real scale (1 unit = 1 m).\n",
        _ => "\n",
    };

    static void ImportSamples()
    {
        Import("com.unity.xr.hands", "HandVisualizer");
        Import("com.unity.xr.interaction.toolkit", "Starter Assets");
        Import("com.unity.xr.interaction.toolkit", "XR Device Simulator");
        Import("com.unity.xr.interaction.toolkit", "Hands Interaction Demo");
    }

    static void Import(string package, string sampleName)
    {
        var samples = Sample.FindByPackage(package, null).ToList();
        var s = samples.FirstOrDefault(x => x.displayName == sampleName);
        if (string.IsNullOrEmpty(s.displayName))
        {
            Debug.LogWarning($"[ProjectBootstrap] Sample '{sampleName}' not found in {package}. Available: " +
                             string.Join(", ", samples.Select(x => x.displayName)));
            return;
        }
        if (s.isImported) { Debug.Log($"[ProjectBootstrap] {sampleName} already imported"); return; }
        bool ok = s.Import(Sample.ImportOptions.HideImportWindow | Sample.ImportOptions.OverridePreviousImports);
        Debug.Log($"[ProjectBootstrap] Imported {sampleName}: {ok} -> {s.importPath}");
    }

    static void EnableOpenXRForStandalone()
    {
        const BuildTargetGroup group = BuildTargetGroup.Standalone;
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
        {
            Directory.CreateDirectory("Assets/XR");
            perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
        }
        if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
        if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

        var general = perTarget.SettingsForBuildTarget(group);
        general.InitManagerOnStart = true;
        bool assigned = XRPackageMetadataStore.AssignLoader(general.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(perTarget);
        Debug.Log($"[ProjectBootstrap] OpenXR loader assigned for PC: {assigned}");

        var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        if (openxr != null)
        {
            foreach (var f in openxr.GetFeatures())
            {
                if (f is OculusTouchControllerProfile || f is ValveIndexControllerProfile || f is HTCViveControllerProfile
                    || f is KHRSimpleControllerProfile)
                {
                    f.enabled = true;
                    EditorUtility.SetDirty(f);
                }
            }
            EditorUtility.SetDirty(openxr);
        }
    }
}
