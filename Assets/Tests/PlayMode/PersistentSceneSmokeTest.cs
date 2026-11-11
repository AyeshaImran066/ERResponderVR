using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Smoke test: ER_Persistent opens, loads the three room scenes additively, has a rig with
/// interactors on both hands, and logs no errors. Run it from Window > General > Test Runner > PlayMode.
/// </summary>
public class PersistentSceneSmokeTest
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
        if (m_Keyboard != null) InputSystem.RemoveDevice(m_Keyboard);
        if (m_Mouse != null) InputSystem.RemoveDevice(m_Mouse);
    }

    [UnityTest]
    public IEnumerator PersistentSceneLoadsRoomsWithoutErrors()
    {
        SceneManager.LoadScene("ER_Persistent", LoadSceneMode.Single);
        for (int i = 0; i < 60; i++) yield return null;

        foreach (var room in new[] { "ER_TriageBay", "ER_Corridor", "ER_TraumaBay" })
            Assert.IsTrue(SceneManager.GetSceneByName(room).isLoaded, $"{room} was not loaded additively");

        Assert.IsNotNull(Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>(), "No XR Origin in ER_Persistent");

        var hands = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Count(m => m.GetType().Name == "ControllerHandPose");
        Assert.AreEqual(2, hands, "Expected a virtual hand on each controller");

        Assert.GreaterOrEqual(Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, 2,
            "Expected near/far interactors on both controllers");
        // Controllers stay inactive until tracked (XRInputModalityManager), so inactive objects are counted.
        // Unexpected Debug.LogError / exceptions fail the test automatically.
    }
}
