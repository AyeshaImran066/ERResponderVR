// Runs the feature self-test: rebuilds Test_Musab, enters Play mode, lets
// ERResponder.Dev.FeatureSelfTest run, then leaves Play mode again.
// Menu: Tools > ER Responder > Musab > 8. Run Feature Test
using ERResponder.Dev;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MusabFeatureTestRunner
{
    const string PendingKey = "ERResponder.Musab.FeatureTestPending";
    const string RunningKey = "ERResponder.Musab.FeatureTestRunning";

    static MusabFeatureTestRunner()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Poll;
    }

    [MenuItem("Tools/ER Responder/Musab/8. Run Feature Test")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorSceneManager.SaveOpenScenes();
        BPMachineBuilder.BuildAll(); // leaves Test_Musab open and saved
        SessionState.SetBool(PendingKey, true);
        EditorApplication.isPlaying = true;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false)) return;
        SessionState.SetBool(PendingKey, false);
        SessionState.SetBool(RunningKey, true);
        new GameObject("Feature Self Test").AddComponent<FeatureSelfTest>();
    }

    static void Poll()
    {
        if (!EditorApplication.isPlaying || !SessionState.GetBool(RunningKey, false)) return;
        if (!FeatureSelfTest.finished) return;
        SessionState.SetBool(RunningKey, false);
        Debug.Log($"[SelfTest] Feature test finished with {FeatureSelfTest.failures} failure(s). Report: Logs/MusabFeatureTest.txt");
        EditorApplication.isPlaying = false;
    }
}
