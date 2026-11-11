using UnityEngine;
using UnityEngine.InputSystem;

namespace ERResponder.Rig
{
    /// <summary>
    /// Virtual hand that replaces a controller model. Sits under the XR controller,
    /// places the hand mesh around the grip and curls the fingers from the
    /// grip (middle, ring, little) and trigger (index) values.
    /// </summary>
    [DisallowMultipleComponent]
    public class ControllerHandPose : MonoBehaviour
    {
        public enum Handedness { Left, Right }

        [SerializeField] Handedness m_Hand = Handedness.Left;
        [SerializeField] Transform m_Model;

        [Header("Input (float actions, 0..1)")]
        [SerializeField] InputActionProperty m_GripValue;
        [SerializeField] InputActionProperty m_TriggerValue;

        [Header("Wrist pose relative to the controller (left hand; mirrored for right)")]
        [SerializeField] Vector3 m_WristPosition = new Vector3(-0.035f, -0.02f, -0.10f);
        [SerializeField] Vector3 m_WristEuler = new Vector3(15f, 0f, 0f);

        [Header("Finger curl")]
        [SerializeField, Range(0f, 110f)] float m_MaxCurlPerJoint = 80f;
        [SerializeField, Range(0f, 1f)] float m_ThumbCurlScale = 0.45f;
        [SerializeField, Range(0f, 1f)] float m_IdleCurl = 0.12f;
        [SerializeField] float m_Smoothing = 18f;

        struct Joint { public Transform t; public Quaternion rest; public Vector3 axis; }

        static readonly string[] k_Fingers = { "Index", "Middle", "Ring", "Little" };
        static readonly string[] k_FingerJoints = { "Proximal", "Intermediate", "Distal" };
        static readonly string[] k_ThumbJoints = { "Proximal", "Distal" };

        Joint[][] m_FingerChains; // 0 = index, 1..3 = middle, ring, little
        Joint[] m_Thumb;
        float m_Grip, m_Trigger;
        bool m_Ready;

        public Handedness hand { get => m_Hand; set => m_Hand = value; }
        public Transform model { get => m_Model; set => m_Model = value; }
        public InputActionProperty gripValue { get => m_GripValue; set => m_GripValue = value; }
        public InputActionProperty triggerValue { get => m_TriggerValue; set => m_TriggerValue = value; }

        /// <summary>Current smoothed grip and trigger values, for other scripts (e.g. haptics).</summary>
        public float grip => m_Grip;
        public float trigger => m_Trigger;

        void Awake() => Initialise();

        void OnEnable()
        {
            m_GripValue.action?.Enable();
            m_TriggerValue.action?.Enable();
        }

        /// <summary>Finds the bones, works out each joint's curl axis and places the hand on the controller.</summary>
        public void Initialise()
        {
            if (m_Model == null && transform.childCount > 0) m_Model = transform.GetChild(0);
            if (m_Model == null) return;

            // Back to rest before measuring, in case this runs more than once.
            if (m_Ready) ApplyCurl(0f, 0f, 0f);

            string p = m_Hand == Handedness.Left ? "L_" : "R_";
            Transform wrist = Find(p + "Wrist");
            Transform indexProx = Find(p + "IndexProximal");
            Transform middleProx = Find(p + "MiddleProximal");
            Transform littleProx = Find(p + "LittleProximal");
            if (wrist == null || indexProx == null || middleProx == null || littleProx == null)
            {
                Debug.LogWarning($"[ControllerHandPose] Hand bones not found under {m_Model.name}", this);
                return;
            }

            // Hand frame from the skeleton itself, so we don't depend on the FBX's axis conventions.
            Vector3 toIndex = indexProx.position - wrist.position;
            Vector3 toLittle = littleProx.position - wrist.position;
            Vector3 palmNormal = Vector3.Cross(toIndex, toLittle).normalized; // palm-down for a left hand
            Vector3 palmDown = m_Hand == Handedness.Left ? palmNormal : -palmNormal;
            Vector3 fingersForward = Vector3.ProjectOnPlane(middleProx.position - wrist.position, palmDown).normalized;

            // Joint chains and their curl axes (each bone rotates toward the palm).
            m_FingerChains = new Joint[k_Fingers.Length][];
            for (int f = 0; f < k_Fingers.Length; f++)
            {
                m_FingerChains[f] = new Joint[k_FingerJoints.Length];
                for (int j = 0; j < k_FingerJoints.Length; j++)
                    m_FingerChains[f][j] = MakeJoint(Find(p + k_Fingers[f] + k_FingerJoints[j]), palmDown);
            }
            m_Thumb = new Joint[k_ThumbJoints.Length];
            for (int j = 0; j < k_ThumbJoints.Length; j++)
                m_Thumb[j] = MakeJoint(Find(p + "Thumb" + k_ThumbJoints[j]), palmDown);

            // Place the model so the wrist sits at the configured pose in this object's space.
            Quaternion handFrameWorld = Quaternion.LookRotation(fingersForward, -palmDown);
            Quaternion handFrameInModel = Quaternion.Inverse(m_Model.rotation) * handFrameWorld;
            Vector3 wristInModel = Vector3.Scale(m_Model.localScale, m_Model.InverseTransformPoint(wrist.position));

            Vector3 pos = m_WristPosition;
            Vector3 euler = m_WristEuler;
            // Fingers point forward, back of hand faces outward (left: -X, right: +X), palm toward the grip.
            Vector3 backOfHand = m_Hand == Handedness.Left ? Vector3.left : Vector3.right;
            if (m_Hand == Handedness.Right) { pos.x = -pos.x; euler.y = -euler.y; euler.z = -euler.z; }
            Quaternion target = Quaternion.Euler(euler) * Quaternion.LookRotation(Vector3.forward, backOfHand);

            m_Model.localRotation = target * Quaternion.Inverse(handFrameInModel);
            m_Model.localPosition = pos - m_Model.localRotation * wristInModel;

            m_Ready = true;
            ApplyCurl(m_IdleCurl, m_IdleCurl, m_IdleCurl);
        }

        Joint MakeJoint(Transform t, Vector3 palmDown)
        {
            var j = new Joint { t = t };
            if (t == null) return j;
            j.rest = t.localRotation;
            Vector3 boneDir = t.childCount > 0 ? (t.GetChild(0).position - t.position) : t.forward;
            Vector3 axisWorld = Vector3.Cross(boneDir.normalized, palmDown);
            if (axisWorld.sqrMagnitude < 1e-6f) axisWorld = t.right;
            j.axis = Quaternion.Inverse(t.rotation) * axisWorld.normalized;
            return j;
        }

        Transform Find(string boneName)
        {
            foreach (var t in m_Model.GetComponentsInChildren<Transform>(true))
                if (t.name == boneName) return t;
            return null;
        }

        void Update()
        {
            if (!m_Ready) return;
            float k = 1f - Mathf.Exp(-m_Smoothing * Time.deltaTime);
            m_Grip = Mathf.Lerp(m_Grip, ReadValue(m_GripValue), k);
            m_Trigger = Mathf.Lerp(m_Trigger, ReadValue(m_TriggerValue), k);

            float index = Mathf.Max(m_IdleCurl, m_Trigger);
            float others = Mathf.Max(m_IdleCurl, m_Grip);
            float thumb = Mathf.Max(m_IdleCurl, Mathf.Max(m_Grip, m_Trigger));
            ApplyCurl(index, others, thumb);
        }

        static float ReadValue(InputActionProperty p)
        {
            var a = p.action;
            return a != null && a.enabled ? Mathf.Clamp01(a.ReadValue<float>()) : 0f;
        }

        void ApplyCurl(float index, float others, float thumb)
        {
            for (int f = 0; f < m_FingerChains.Length; f++)
            {
                float c = f == 0 ? index : others;
                foreach (var j in m_FingerChains[f])
                    if (j.t != null) j.t.localRotation = j.rest * Quaternion.AngleAxis(c * m_MaxCurlPerJoint, j.axis);
            }
            foreach (var j in m_Thumb)
                if (j.t != null) j.t.localRotation = j.rest * Quaternion.AngleAxis(thumb * m_MaxCurlPerJoint * m_ThumbCurlScale, j.axis);
        }
    }
}
