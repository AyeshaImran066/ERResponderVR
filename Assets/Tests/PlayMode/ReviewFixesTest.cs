using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// The start position, the patient model, wrong-tag feedback, the monitors that hide their values, the black view
/// inside solid things, and the hands after a restart, all in ER_Persistent. The steps live in
/// ERResponder.Dev.ReviewFixesTest (Assembly-CSharp); any failed step logs an error.
/// </summary>
public class ReviewFixesPlayModeTest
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
    public IEnumerator ReviewFixesWork()
    {
        SceneManager.LoadScene("ER_Persistent", LoadSceneMode.Single);
        yield return null;

        var type = System.Type.GetType("ERResponder.Dev.ReviewFixesTest, Assembly-CSharp");
        Assert.IsNotNull(type, "ReviewFixesTest script not found");
        bool finished = false;
        Application.LogCallback onLog = (msg, trace, logType) =>
        {
            if (msg.StartsWith("[ReviewFixesTest] PASS") || msg.Contains("check(s) failed")) finished = true;
        };
        Application.logMessageReceived += onLog;
        LogAssert.Expect(LogType.Log, new Regex(@"\[ReviewFixesTest\] PASS"));
        new GameObject("ReviewFixesTest").AddComponent(type);

        var clock = System.Diagnostics.Stopwatch.StartNew();   // real time, whatever Time.timeScale is
        while (!finished && clock.Elapsed.TotalSeconds < 100) yield return null;
        Application.logMessageReceived -= onLog;
        Assert.IsTrue(finished, "The review-fixes run did not finish within 100 s");
    }
}
