using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// Opens and closes the two forceps arms (Forceps_ArmL / Forceps_ArmR) around the Hinge empty.
    /// Thumb forceps spring open, so the jaws rest open and close as the holding hand pulls the
    /// trigger (analogue on a headset, on/off in the simulator). Let go of the forceps and they open.
    /// Only the arm transforms move; the root, its XRGrabInteractable, Rigidbody, collider and
    /// Instrument component are left exactly as they are.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    [AddComponentMenu("ER Responder/Trauma Bay/Forceps Jaws")]
    public class ForcepsJaws : MonoBehaviour
    {
        [Header("Model parts (found by name if left empty)")]
        [SerializeField] Transform m_ArmLeft;
        [SerializeField] Transform m_ArmRight;
        [SerializeField] Transform m_Hinge;
        [SerializeField] Transform m_Tip;

        [Header("Movement (degrees per arm, + = apart)")]
        [Tooltip("Angle of each arm when the trigger is released. 5 degrees opens the tips about 2.5 cm apart.")]
        [SerializeField, Range(0f, 15f)] float m_OpenAngle = 5f;
        [Tooltip("Angle of each arm with the trigger fully pulled. 0 = as modelled (tips 3 mm apart). " +
                 "The modelled tips (inner faces 1.5 mm off the centre line, 140 mm from the hinge) touch at about -0.61 degrees; " +
                 "-0.6 leaves them visually closed without crossing.")]
        [SerializeField, Range(-3f, 3f)] float m_ClosedAngle = -0.6f;
        [Tooltip("Seconds to go from fully open to fully closed.")]
        [SerializeField, Range(0.02f, 1f)] float m_CloseSeconds = 0.12f;

        XRGrabInteractable m_Grab;
        bool m_ActivatedByEvent;
        float m_Closure;          // 0 = open, 1 = closed
        float m_AppliedAngle = float.NaN;
        float? m_StopAngle;
        bool m_Ready;

        struct Arm
        {
            public Transform t;
            public Vector3 restPos;
            public Quaternion restRot;
            public Vector3 pivot;   // hinge, in the arm's parent space
            public Vector3 axis;    // opening axis, in the arm's parent space
        }

        Arm m_Left, m_Right;

        /// <summary>0 = fully open, 1 = fully closed (after smoothing).</summary>
        public float closure => m_Closure;

        /// <summary>The Tip empty (where the jaws meet). Falls back to this transform.</summary>
        public Transform tip => m_Tip != null ? m_Tip : transform;

        public Transform hinge => m_Hinge;
        public bool isReady => m_Ready;

        public float openAngle { get => m_OpenAngle; set => m_OpenAngle = Mathf.Max(value, m_ClosedAngle + k_MinTravel); }
        public float closedAngle { get => m_ClosedAngle; set => m_ClosedAngle = Mathf.Min(value, m_OpenAngle - k_MinTravel); }

        public Transform armLeft { get => m_ArmLeft; set => m_ArmLeft = value; }
        public Transform armRight { get => m_ArmRight; set => m_ArmRight = value; }
        public Transform hingePoint { get => m_Hinge; set => m_Hinge = value; }
        public Transform tipPoint { get => m_Tip; set => m_Tip = value; }

        /// <summary>
        /// Stops the arms closing past this angle (something is between the jaws), or null for no stop.
        /// Set by <see cref="ForcepsClamp"/> while it holds a cotton ball.
        /// </summary>
        public float? stopAngle { get => m_StopAngle; set => m_StopAngle = value; }

        const float k_MinTravel = 0.5f;   // degrees between closed and open

        void OnValidate()
        {
            m_ClosedAngle = Mathf.Clamp(m_ClosedAngle, -3f, 3f);
            m_OpenAngle = Mathf.Clamp(Mathf.Max(m_OpenAngle, m_ClosedAngle + k_MinTravel), 0f, 15f);
            if (m_OpenAngle < m_ClosedAngle + k_MinTravel) m_ClosedAngle = m_OpenAngle - k_MinTravel;
            m_CloseSeconds = Mathf.Clamp(m_CloseSeconds, 0.02f, 1f);
        }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            if (m_ArmLeft == null) m_ArmLeft = FindDeep(transform, "Forceps_ArmL");
            if (m_ArmRight == null) m_ArmRight = FindDeep(transform, "Forceps_ArmR");
            if (m_Hinge == null) m_Hinge = FindDeep(transform, "Hinge");
            if (m_Tip == null) m_Tip = FindDeep(transform, "Tip");

            if (m_ArmLeft == null || m_ArmRight == null || m_Hinge == null || m_Tip == null)
            {
                Debug.LogWarning("[ForcepsJaws] Forceps_ArmL, Forceps_ArmR, Hinge or Tip not found; the jaws will not move.", this);
                return;
            }
            Measure();
        }

        /// <summary>Works out each arm's rest pose and opening axis from the model itself (no axis conventions assumed).</summary>
        void Measure()
        {
            Vector3 hingeW = m_Hinge.position;
            Vector3 length = m_Tip.position - hingeW;
            if (length.sqrMagnitude < 1e-8f)
            {
                Debug.LogWarning("[ForcepsJaws] Hinge and Tip are at the same place; the jaws will not move.", this);
                return;
            }
            length.Normalize();

            Vector3 latL = Vector3.ProjectOnPlane(ArmCentre(m_ArmLeft) - hingeW, length);
            Vector3 latR = Vector3.ProjectOnPlane(ArmCentre(m_ArmRight) - hingeW, length);
            // If one arm sits on the centre line, use the mirror of the other; if both do, use the side axis.
            if (latL.sqrMagnitude < 1e-10f && latR.sqrMagnitude >= 1e-10f) latL = -latR;
            if (latR.sqrMagnitude < 1e-10f && latL.sqrMagnitude >= 1e-10f) latR = -latL;
            if (latL.sqrMagnitude < 1e-10f) { latL = -transform.right; latR = transform.right; }

            m_Left = MakeArm(m_ArmLeft, hingeW, length, latL.normalized);
            m_Right = MakeArm(m_ArmRight, hingeW, length, latR.normalized);
            m_Ready = true;
        }

        static Arm MakeArm(Transform t, Vector3 hingeW, Vector3 length, Vector3 lateral)
        {
            // Rotating the length direction about (length x lateral) by a positive angle moves the tip toward 'lateral', i.e. apart.
            Vector3 axisW = Vector3.Cross(length, lateral).normalized;
            var parent = t.parent;
            return new Arm
            {
                t = t,
                restPos = t.localPosition,
                restRot = t.localRotation,
                pivot = parent != null ? parent.InverseTransformPoint(hingeW) : hingeW,
                axis = parent != null ? parent.InverseTransformDirection(axisW).normalized : axisW,
            };
        }

        static Vector3 ArmCentre(Transform arm)
        {
            var mf = arm.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) return arm.TransformPoint(mf.sharedMesh.bounds.center);
            var r = arm.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : arm.position;
        }

        void OnEnable()
        {
            if (m_Grab == null) return;
            m_Grab.activated.AddListener(OnActivated);
            m_Grab.deactivated.AddListener(OnDeactivated);
            m_Grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            if (m_Grab == null) return;
            m_Grab.activated.RemoveListener(OnActivated);
            m_Grab.deactivated.RemoveListener(OnDeactivated);
            m_Grab.selectExited.RemoveListener(OnSelectExited);
            m_ActivatedByEvent = false;
        }

        void OnActivated(ActivateEventArgs args) => m_ActivatedByEvent = true;
        void OnDeactivated(DeactivateEventArgs args) => m_ActivatedByEvent = false;

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (!IsHeldByHand()) m_ActivatedByEvent = false;
        }

        void Start() => Apply(true);

        void Update()
        {
            if (!m_Ready) return;
            float target = ReadSqueeze();
            float speed = 1f / Mathf.Max(0.01f, m_CloseSeconds);
            m_Closure = Mathf.MoveTowards(m_Closure, target, speed * Time.deltaTime);
            Apply(false);
        }

        /// <summary>How hard the holding hand squeezes, 0..1. Zero when nobody holds the forceps.</summary>
        float ReadSqueeze()
        {
            if (m_Grab == null || !m_Grab.isSelected) return 0f;
            float value = 0f;
            bool held = false;
            foreach (var interactor in m_Grab.interactorsSelecting)
            {
                if (interactor is XRSocketInteractor) continue;
                held = true;
                if (interactor is XRBaseInputInteractor input && input.activateInput != null)
                    value = Mathf.Max(value, Mathf.Clamp01(input.activateInput.ReadValue()));
            }
            if (!held) return 0f;
            // The Activate event covers interactors whose activate input cannot be read as a value
            // (it reads 0 while the event says the trigger is held). A readable analogue value wins.
            if (m_ActivatedByEvent && value < 0.05f) value = 1f;
            return value;
        }

        bool IsHeldByHand() =>
            m_Grab != null && m_Grab.isSelected && m_Grab.interactorsSelecting.Any(i => !(i is XRSocketInteractor));

        /// <summary>The arm angle for the current closure, honouring the stop.</summary>
        public float currentAngle
        {
            get
            {
                float a = Mathf.Lerp(m_OpenAngle, m_ClosedAngle, m_Closure);
                if (m_StopAngle.HasValue) a = Mathf.Max(a, m_StopAngle.Value);
                return Mathf.Clamp(a, m_ClosedAngle, m_OpenAngle);   // never past the limits, whatever the stop says
            }
        }

        void Apply(bool force)
        {
            if (!m_Ready) return;
            float a = currentAngle;
            if (!force && Mathf.Abs(a - m_AppliedAngle) < 0.001f) return;
            m_AppliedAngle = a;
            Pose(m_Left, a);
            Pose(m_Right, a);
        }

        static void Pose(Arm arm, float angle)
        {
            if (arm.t == null) return;
            var q = Quaternion.AngleAxis(angle, arm.axis);
            arm.t.localPosition = arm.pivot + q * (arm.restPos - arm.pivot);
            arm.t.localRotation = q * arm.restRot;
        }

        static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
