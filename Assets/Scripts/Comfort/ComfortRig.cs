using System.Collections;
using System.Collections.Generic;
using ERResponder.Session;
using ERResponder.TraumaBay;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace ERResponder.Comfort
{
    /// <summary>
    /// Makes the headset build comfortable without touching anyone's scene (created automatically at start-up):
    ///  - left stick moves (teleport, or a slow walk if chosen in the start menu), right stick turns in 15 degree steps, no jumping;
    ///  - far-grabbed objects fly to the hand so they move 1:1 with it, and a held object does not block the teleport arc;
    ///  - the eye height is set to 1.6 m when START is pressed, whether the user sits or stands;
    ///  - the whole floor can be teleported to; the user lands on the nearest free spot;
    ///  - a user who ends up outside the hospital is brought back in;
    ///  - the start menu, step panel, pointer arrow and lost-item recovery are added.
    /// </summary>
    [DisallowMultipleComponent]
    public class ComfortRig : MonoBehaviour
    {
        const float k_EyeHeight = 1.6f;
        const float k_WalkSpeed = 1.0f;
        const float k_OutsideSeconds = 0.6f;
        const string k_GameScene = "ER_Persistent";

        static ComfortRig s_Instance;

        /// <summary>Slow walking with the left stick instead of teleporting. Off by default: it can cause motion sickness.</summary>
        public static bool walk;

        XROrigin m_Origin;
        Vector3 m_StartFloor;            // where the scene puts the user, and which way they face
        Quaternion m_StartFacing = Quaternion.identity;
        float m_CameraOffset = k_EyeHeight;
        Vector3 m_LastPos, m_LastSafe;   // where the user stands (under the head), not the rig's centre
        bool m_HaveLast, m_WasWorn, m_FirstCentre, m_TriageReminderShown;
        float m_OutsideSince = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_Instance = null; walk = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (s_Instance != null) return;
            var go = new GameObject("ComfortRig");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<ComfortRig>();
        }

        static bool inGame => SceneManager.GetSceneByName(k_GameScene).isLoaded;

        void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        IEnumerator Start()
        {
            StepHud.Ensure();
            if (inGame) BeginSession();
            var wait = new WaitForSecondsRealtime(1.0f);
            while (true)
            {
                Apply();
                yield return wait;
            }
        }

        // Restart in the pause menu loads the game scene again.
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == k_GameScene) BeginSession();
            else if (mode == LoadSceneMode.Additive) Apply();
        }

        void BeginSession()
        {
            m_Origin = FindAnyObjectByType<XROrigin>();
            m_HaveLast = m_FirstCentre = m_TriageReminderShown = false;
            m_OutsideSince = -1f;
            m_CameraOffset = k_EyeHeight;
            if (m_Origin != null)
            {
                m_StartFloor = m_Origin.transform.position;
                m_StartFacing = m_Origin.transform.rotation;
            }
            SessionGuide.practiceSkipped = false;
            StepHud.ResetForNewSession();
            StepPointer.Ensure();
            StartMenu.ShowWelcome();
            Apply();
        }

        // ---------------------------------------------------------------- settings, kept up to date once a second

        void Apply()
        {
            if (m_Origin == null) m_Origin = FindAnyObjectByType<XROrigin>();
            ApplySticks();

            foreach (var snap in FindObjectsByType<SnapTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!Mathf.Approximately(snap.turnAmount, 15f)) snap.turnAmount = 15f;
            foreach (var jump in FindObjectsByType<JumpProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (jump.enabled) jump.enabled = false;   // A is "show the step", and jumping makes people sick

            foreach (var hand in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // Far grab used to leave the object where it was, so moving the arm swung it around the ray.
                if (hand.farAttachMode != InteractorFarAttachMode.Near) hand.farAttachMode = InteractorFarAttachMode.Near;
                // The other hand can still take an item out of this one (see HeldItemPassThrough).
                if (hand.nearInteractionCaster is SphereInteractionCaster near && (near.physicsLayerMask & (1 << HeldItemPassThrough.HeldLayer)) == 0)
                    near.physicsLayerMask |= 1 << HeldItemPassThrough.HeldLayer;
            }

            if (m_Origin != null)
            {
                if (m_Origin.RequestedTrackingOriginMode != XROrigin.TrackingOriginMode.Device)
                    m_Origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
                if (!Mathf.Approximately(m_Origin.CameraYOffset, m_CameraOffset)) m_Origin.CameraYOffset = m_CameraOffset;
            }

            foreach (var tut in FindObjectsByType<ERResponder.UI.TutorialStation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                EnlargePanel(tut.GetComponentInChildren<Canvas>(true));

            WholeFloorTeleport.ReplaceStrips();
            ItemRespawner.AddToAll();
            HeldItemPassThrough.AddToAll();
            RemindAboutTriage();
        }

        // Left stick: move. Right stick: turn. Both used to do both, which was confusing.
        void ApplySticks()
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Name != "ControllerInputActionManager") continue;
                bool left = mb.name.StartsWith("Left");
                Set(mb, "smoothMotionEnabled", left && walk);
                Set(mb, "smoothTurnEnabled", false);
            }
            foreach (var move in FindObjectsByType<ContinuousMoveProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!Mathf.Approximately(move.moveSpeed, k_WalkSpeed)) move.moveSpeed = k_WalkSpeed;

            foreach (var manager in FindObjectsByType<InputActionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var asset in manager.actionAssets)
                {
                    if (asset == null) continue;
                    Silence(asset.FindAction("XRI Left Locomotion/Snap Turn"), true);
                    Silence(asset.FindAction("XRI Right Locomotion/Teleport Mode"), !walk);   // walkers can still teleport with the right stick
                }
        }

        static void Set(MonoBehaviour target, string property, bool value)
        {
            var p = target.GetType().GetProperty(property);
            if (p != null && p.CanWrite && (bool)p.GetValue(target) != value) p.SetValue(target, value);
        }

        static void Silence(InputAction action, bool silent)
        {
            if (action == null) return;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                bool isSilent = action.bindings[i].overridePath == string.Empty;
                if (silent && !isSilent) action.ApplyBindingOverride(i, string.Empty);
                else if (!silent && isSilent) action.RemoveBindingOverride(i);
            }
        }

        static void EnlargePanel(Canvas canvas)
        {
            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace || canvas.GetComponent<PanelEnlarged>() != null) return;
            canvas.gameObject.AddComponent<PanelEnlarged>();
            canvas.transform.localScale *= 1.6f;
        }

        // Walking into the Trauma Bay with untagged patients is allowed, but the user should know.
        void RemindAboutTriage()
        {
            if (m_TriageReminderShown || m_Origin == null || m_Origin.Camera == null || !StartMenu.hasStarted) return;
            var rec = SessionData.current;
            var procedure = FindAnyObjectByType<TraumaBayProcedure>();
            if (rec == null || procedure == null || procedure.wound == null || rec.triage.Count >= 4) return;
            if (Vector3.Distance(StandingPoint(), Vector3.ProjectOnPlane(procedure.wound.transform.position, Vector3.up)) > 2.6f) return;
            m_TriageReminderShown = true;
            StepHud.Toast($"{4 - rec.triage.Count} of 4 patients still have no tag. Follow the blue line back to the Triage Bay and tag them first.", 8f);
        }

        // ---------------------------------------------------------------- where the user is

        // The floor point under the head. XRI puts this point, not the rig's centre, on a teleport target; the two
        // differ as soon as the user has taken a real step.
        Vector3 StandingPoint()
        {
            Vector3 rig = m_Origin.transform.position;
            var cam = m_Origin.Camera;
            return cam != null ? new Vector3(cam.transform.position.x, rig.y, cam.transform.position.z) : rig;
        }

        /// <summary>Puts the user back at the start position, facing the start direction, with the eyes at 1.6 m.</summary>
        public static void Recentre()
        {
            if (s_Instance != null && s_Instance.m_Origin != null) s_Instance.PutAt(s_Instance.m_StartFloor, true);
        }

        void PutAt(Vector3 floor, bool faceStart)
        {
            var cam = m_Origin.Camera;
            if (cam == null) return;
            // The headset reports the height above where tracking started, which can be a table or a chair.
            float headLocal = m_Origin.CameraInOriginSpaceHeight - m_Origin.CameraFloorOffsetObject.transform.localPosition.y;
            m_CameraOffset = k_EyeHeight - headLocal;
            m_Origin.CameraYOffset = m_CameraOffset;
            var offset = m_Origin.CameraFloorOffsetObject.transform;   // now, not when the headset next reports itself
            offset.localPosition = new Vector3(offset.localPosition.x, m_CameraOffset, offset.localPosition.z);
            if (faceStart) m_Origin.MatchOriginUpCameraForward(Vector3.up, m_StartFacing * Vector3.forward);
            m_Origin.MoveCameraToWorldLocation(new Vector3(floor.x, floor.y + k_EyeHeight, floor.z));
            var p = m_Origin.transform.position;
            m_Origin.transform.position = new Vector3(p.x, floor.y, p.z);
            Physics.SyncTransforms();
            m_LastPos = m_LastSafe = StandingPoint();
            m_HaveLast = true;
            m_OutsideSince = -1f;
            StartMenu.Reposition();
        }

        void LateUpdate()
        {
            if (m_Origin == null || m_Origin.Camera == null || !inGame) return;

            // The headset was put on (perhaps after the game had started on a table): start from the right place.
            bool worn = IsWorn();
            if (worn && (!m_WasWorn || !m_FirstCentre) && !StartMenu.hasStarted) { m_FirstCentre = true; PutAt(m_StartFloor, true); }
            m_WasWorn = worn;

            Vector3 pos = StandingPoint();
            if (!m_HaveLast) { m_HaveLast = true; m_LastPos = m_LastSafe = pos; return; }
            bool jumped = (pos - m_LastPos).sqrMagnitude > 0.09f;   // more than 30 cm in one frame
            m_LastPos = pos;

            bool outside = pos.y < -0.3f || !StandingSpace.HasFloor(m_Origin.Camera.transform.position, m_Origin.transform);
            if (outside)
            {
                if (m_OutsideSince < 0f) m_OutsideSince = Time.unscaledTime;
                if (Time.unscaledTime - m_OutsideSince >= k_OutsideSeconds)
                {
                    PutAt(m_LastSafe.y > -0.1f ? m_LastSafe : m_StartFloor, false);
                    StepHud.Toast("You left the hospital, so you were brought back in. Move with the LEFT STICK, not by walking.", 5f);
                }
                return;
            }
            m_OutsideSince = -1f;

            if (!StandingSpace.IsBlocked(pos, m_Origin.transform)) { m_LastSafe = pos; return; }
            if (!jumped) return;
            // A jump into something solid (only possible if another script moved the rig): undo it.
            m_Origin.transform.position += m_LastSafe - pos;
            m_LastPos = m_LastSafe;
        }

        static bool IsWorn()
        {
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid) return true;   // no headset (editor)
            return !head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.userPresence, out bool present) || present;
        }
    }

    /// <summary>Marks a panel that has already been enlarged.</summary>
    public class PanelEnlarged : MonoBehaviour { }
}
