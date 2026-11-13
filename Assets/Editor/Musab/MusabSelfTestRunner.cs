// Runs the instrument self-test: rebuilds the prefab and Test_Musab, enters Play mode,
// lets ERResponder.Dev.InstrumentSelfTest run, then leaves Play mode again.
// Menu: Tools > ER Responder > Musab > 4. Run Self Test
using ERResponder.Dev;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MusabSelfTestRunner
{
    const string PendingKey = "ERResponder.Musab.SelfTestPending";
    const string RunningKey = "ERResponder.Musab.SelfTestRunning";

    static MusabSelfTestRunner()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Poll;
    }

    [MenuItem("Tools/ER Responder/Musab/4. Run Self Test")]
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
        new GameObject("Instrument Self Test").AddComponent<InstrumentSelfTest>();
    }

    static void Poll()
    {
        if (!EditorApplication.isPlaying || !SessionState.GetBool(RunningKey, false)) return;
        if (!InstrumentSelfTest.finished) return;
        SessionState.SetBool(RunningKey, false);
        Debug.Log($"[SelfTest] Finished with {InstrumentSelfTest.failures} failure(s). Report: Logs/MusabSelfTest.txt");
        EditorApplication.isPlaying = false;
    }
}
