using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using XRController = UnityEngine.InputSystem.XR.XRController;

namespace ERResponder.Rig
{
    /// <summary>
    /// Brings the hands back when they stay off. XRInputModalityManager switches a controller object on when it
    /// sees the controller start tracking; after Pause > Restart the controllers are already tracking, so that
    /// moment can be missed and both hands stay dead until the controllers are reconnected. Twice a second this
    /// checks for a tracked controller whose object is off, and makes the manager look again.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRInputModalityManager))]
    [AddComponentMenu("ER Responder/Controller Recovery")]
    public class ControllerRecovery : MonoBehaviour
    {
        const float k_Interval = 0.5f;

        XRInputModalityManager m_Manager;
        float m_NextCheck;
        bool m_WasStuck;

        /// <summary>How often a hand had to be brought back (for tests).</summary>
        public int recoveries { get; private set; }

        void Awake() => m_Manager = GetComponent<XRInputModalityManager>();

        void OnEnable() => m_NextCheck = Time.unscaledTime + k_Interval;

        void Update()
        {
            if (Time.unscaledTime < m_NextCheck) return;   // unscaled: also while paused
            m_NextCheck = Time.unscaledTime + k_Interval;

            foreach (var input in FindObjectsByType<InputActionManager>(FindObjectsSortMode.None))
                foreach (var asset in input.actionAssets)
                    if (asset != null && !asset.enabled) asset.Enable();   // only when the whole asset is off

            bool left = IsStuck(CommonUsages.LeftHand, m_Manager.leftController, m_Manager.leftHand);
            bool right = IsStuck(CommonUsages.RightHand, m_Manager.rightController, m_Manager.rightHand);
            bool stuck = left || right;
            if (!stuck || !m_WasStuck) { m_WasStuck = stuck; return; }   // give the manager one interval to do it itself

            m_WasStuck = false;
            recoveries++;
            m_Manager.enabled = false;
            m_Manager.enabled = true;     // OnEnable looks at the devices again
            // The manager follows one device per hand; if it picked one that isn't tracking, use the one that is.
            if (left && !IsOn(m_Manager.leftController)) m_Manager.leftController.SetActive(true);
            if (right && !IsOn(m_Manager.rightController)) m_Manager.rightController.SetActive(true);
            Debug.Log($"[ControllerRecovery] Hands switched back on ({(left ? "left " : "")}{(right ? "right" : "")})");
        }

        static bool IsStuck(UnityEngine.InputSystem.Utilities.InternedString hand, GameObject controller, GameObject trackedHand) =>
            controller != null && !controller.activeSelf && !IsOn(trackedHand) && IsTracked(hand);

        static bool IsOn(GameObject go) => go != null && go.activeSelf;

        static bool IsTracked(UnityEngine.InputSystem.Utilities.InternedString hand)
        {
            foreach (var device in InputSystem.devices)
                if (device is XRController c && c.usages.Contains(hand) && c.isTracked.isPressed) return true;
            return false;
        }
    }
}
