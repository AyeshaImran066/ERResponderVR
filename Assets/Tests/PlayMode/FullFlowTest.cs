using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// End-to-end run of a whole session in ER_Persistent: Triage Bay, corridor, Trauma Bay and the ending
/// screen. The steps live in ERResponder.Dev.FullFlowTest (Assembly-CSharp); any failed step logs an error.
/// </summary>
public class FullFlowPlayModeTest
{
    Keyboard m_Keyboard;
    Mouse m_Mouse;

    [SetUp]
    public void SetUp()
    {
        if (Keyboard.current == null) m_Keyboard = InputSystem.AddDevice<Keyboard>();
        if (Mouse.current == null) m_Mouse = InputSystem.AddDevice<Mouse>();
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        if (m_Keyboard != null) InputSystem.RemoveDevice(m_Keyboard);
        if (m_Mouse != null) InputSystem.RemoveDevice(m_Mouse);
    }

    [UnityTest, Timeout(240000)]
    public IEnumerator FullSessionFromTriageToEndingScreen()
    {
        SceneManager.LoadScene("ER_Persistent", LoadSceneMode.Single);
        yield return null;

        var type = System.Type.GetType("ERResponder.Dev.FullFlowTest, Assembly-CSharp");
        Assert.IsNotNull(type, "FullFlowTest script not found");
        bool finished = false;
        Application.LogCallback onLog = (msg, trace, logType) =>
        {
            if (msg.StartsWith("[FullFlowTest] PASS") || msg.Contains("check(s) failed")) finished = true;
        };
        Application.logMessageReceived += onLog;
        LogAssert.Expect(LogType.Log, new Regex(@"\[FullFlowTest\] PASS"));
        new GameObject("FullFlowTest").AddComponent(type);

        var clock = System.Diagnostics.Stopwatch.StartNew();   // real time, whatever Time.timeScale is
        while (!finished && clock.Elapsed.TotalSeconds < 150) yield return null;
        Application.logMessageReceived -= onLog;
        Assert.IsTrue(finished, "The full-flow run did not finish within 150 s");
    }
}
