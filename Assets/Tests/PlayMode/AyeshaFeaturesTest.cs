using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Runs the self test in Test_Ayesha: penlight and pupils, vitals reaching the instruments,
/// triage tags, feedback outlines and the pause menu. Any failed check logs an error and fails this test.
/// </summary>
public class AyeshaFeaturesTest
{
    Keyboard m_Keyboard;
    Mouse m_Mouse;

    [SetUp]
    public void SetUp()
    {
        // Batch-mode runs have no keyboard or mouse; the XR Device Simulator needs both.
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

    [UnityTest]
    public IEnumerator AyeshaWeek2And3FeaturesWork()
    {
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            "Assets/Scenes/Test/Test_Ayesha.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
        yield return null;
        yield return null;

        var selfTest = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("SelfTest"));
        Assert.IsNotNull(selfTest, "Test_Ayesha has no SelfTest object");

        LogAssert.Expect(LogType.Log, new Regex(@"\[AyeshaSelfTest\] PASS"));
        selfTest.SetActive(true);
        for (float t = 0; t < 12f; t += Time.unscaledDeltaTime) yield return null;
    }
}
