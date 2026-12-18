using System.Collections;
using ERResponder.TraumaBay;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace ERResponder.Comfort
{
    /// <summary>
    /// Makes the headset build comfortable without touching anyone's scene (created automatically at start-up):
    ///  - no smooth walking (thumbsticks teleport) and small 15 degree snap turns;
    ///  - far-grabbed objects fly to the hand so they move 1:1 with it;
    ///  - fixed eye height of 1.6 m, so patients look the right size whether the user sits or stands;
    ///  - a teleport that would put the body inside a wall, bed or patient is undone;
    ///  - dropped items return (ItemRespawner), the wrist guide and the floating step panel are added;
    ///  - the wound dressing gets a longer release window and shows why it was refused.
    /// </summary>
    [DisallowMultipleComponent]
    public class ComfortRig : MonoBehaviour
    {
        const float k_EyeHeight = 1.6f;
        const float k_BodyRadius = 0.3f;

        XROrigin m_Origin;
        Vector3 m_LastPos, m_LastSafe;   // where the user stands (under the head), not the rig's centre
        bool m_HaveLast;
        readonly Collider[] m_Hits = new Collider[16];
        float m_NextWarn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<ComfortRig>() != null) return;
            var go = new GameObject("ComfortRig");
            DontDestroyOnLoad(go);
            go.AddComponent<ComfortRig>();
        }

        IEnumerator Start()
        {
            StepHud.Ensure();
            var wait = new WaitForSeconds(1.0f);
            while (true)
            {
                Apply();
                yield return wait;
            }
        }

        void Apply()
        {
            // Left stick walked smoothly at 2.5 m/s (the main cause of motion sickness). Teleport instead.
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Name != "ControllerInputActionManager") continue;
                var smoothMove = mb.GetType().GetProperty("smoothMotionEnabled");
                var smoothTurn = mb.GetType().GetProperty("smoothTurnEnabled");
                if (smoothMove != null && smoothMove.CanWrite && (bool)smoothMove.GetValue(mb)) smoothMove.SetValue(mb, false);
                if (smoothTurn != null && smoothTurn.CanWrite && (bool)smoothTurn.GetValue(mb)) smoothTurn.SetValue(mb, false);
            }

            // Small snap turns (45 degrees felt like a jump).
            foreach (var snap in FindObjectsByType<SnapTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!Mathf.Approximately(snap.turnAmount, 15f)) snap.turnAmount = 15f;

            // Far grab used to leave the object where it was, so moving the arm swung it around the ray.
            foreach (var hand in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (hand.farAttachMode != InteractorFarAttachMode.Near) hand.farAttachMode = InteractorFarAttachMode.Near;

            // Fixed eye height: the same view for a standing or a seated user.
            if (m_Origin == null) m_Origin = FindAnyObjectByType<XROrigin>();
            if (m_Origin != null)
            {
                if (m_Origin.RequestedTrackingOriginMode != XROrigin.TrackingOriginMode.Device)
                    m_Origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
                if (!Mathf.Approximately(m_Origin.CameraYOffset, k_EyeHeight)) m_Origin.CameraYOffset = k_EyeHeight;
            }

            // Wound dressing: longer window after letting go, and say why when it is refused.
            foreach (var wd in FindObjectsByType<WoundDressing>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (wd.releaseWindowSeconds < 1.5f) wd.releaseWindowSeconds = 1.5f;
                if (wd.GetComponent<DressingHint>() == null) wd.gameObject.AddComponent<DressingHint>();
            }

            // Bedside boxes and the tutorial panel were too small to read in the headset: make them 1.6x larger.
            foreach (var box in FindObjectsByType<ERResponder.UI.BedsideUIBox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                EnlargePanel(box.GetComponentInParent<Canvas>());
            foreach (var tut in FindObjectsByType<ERResponder.UI.TutorialStation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                EnlargePanel(tut.GetComponentInChildren<Canvas>(true));

            ItemRespawner.AddToAll();
            WristGuide.EnsureOnLeftController();
        }

        static void EnlargePanel(Canvas canvas)
        {
            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace || canvas.GetComponent<PanelEnlarged>() != null) return;
            canvas.gameObject.AddComponent<PanelEnlarged>();
            canvas.transform.localScale *= 1.6f;
        }

        // The floor point under the head. XRI puts this point, not the rig's centre, on a teleport target; the two
        // differ as soon as the user has taken a real step.
        Vector3 StandingPoint()
        {
            Vector3 rig = m_Origin.transform.position;
            var cam = m_Origin.Camera;
            return cam != null ? new Vector3(cam.transform.position.x, rig.y, cam.transform.position.z) : rig;
        }

        // A teleport moves the user in one step. If the body ends up inside something solid, go back.
        void LateUpdate()
        {
            if (m_Origin == null) return;
            Vector3 pos = StandingPoint();
            if (!m_HaveLast) { m_HaveLast = true; m_LastPos = m_LastSafe = pos; return; }

            bool jumped = (pos - m_LastPos).sqrMagnitude > 0.09f;   // more than 30 cm in one frame
            m_LastPos = pos;
            if (!jumped)
            {
                if (!BodyBlocked(pos)) m_LastSafe = pos;
                return;
            }

            if (BodyBlocked(pos))
            {
                m_Origin.transform.position += m_LastSafe - pos;
                m_LastPos = m_LastSafe;
                if (Time.unscaledTime > m_NextWarn)
                {
                    m_NextWarn = Time.unscaledTime + 3f;
                    StepHud.Toast("You cannot stand there (wall, bed or patient). Teleport to a free spot on the floor.", 4f);
                }
            }
            else m_LastSafe = pos;
        }

        bool BodyBlocked(Vector3 floorPos)
        {
            // Capsule from 0.35 m to 1.5 m above the floor: ignores the floor itself, catches walls, beds and patients.
            Vector3 a = floorPos + Vector3.up * 0.35f, b = floorPos + Vector3.up * 1.5f;
            int n = Physics.OverlapCapsuleNonAlloc(a, b, k_BodyRadius, m_Hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = m_Hits[i];
                if (c == null || c.transform.IsChildOf(m_Origin.transform)) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;                       // loose items
                if (c.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() != null) continue;
                return true;
            }
            return false;
        }
    }

    /// <summary>Marks a panel that has already been enlarged.</summary>
    public class PanelEnlarged : MonoBehaviour { }

    /// <summary>Shows the wound-dressing refusal message on the floating panel.</summary>
    public class DressingHint : MonoBehaviour
    {
        void OnEnable()
        {
            var wd = GetComponent<WoundDressing>();
            if (wd != null) wd.onWrongStep.AddListener(OnWrong);
        }

        void OnDisable()
        {
            var wd = GetComponent<WoundDressing>();
            if (wd != null) wd.onWrongStep.RemoveListener(OnWrong);
        }

        static void OnWrong(string message)
        {
            StepHud.Toast("Not yet. First clean the wound:\nforceps → cotton ball → dip in pyodine → dab the wound → drop cotton in the yellow bin. Then place the bandage.", 8f);
        }
    }
}
