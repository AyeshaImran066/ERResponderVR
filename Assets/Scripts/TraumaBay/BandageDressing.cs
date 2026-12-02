using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// The adhesive dressing (Bandage prefab, <see cref="InstrumentKind.Bandage"/>). It is carried like any other
    /// instrument; letting go of it on a cleaned wound snaps it into the wound's dressing socket
    /// (<see cref="WoundDressing"/>), which then fixes it in place with its pad (the model's Contact empty) on
    /// the wound. Once applied it can no longer be picked up, so it can only be applied once.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Instrument))]
    [AddComponentMenu("ER Responder/Trauma Bay/Bandage Dressing")]
    public class BandageDressing : MonoBehaviour
    {
        [Tooltip("Centre of the pad face (the side that goes on the wound). Found by the name 'Contact' if empty.")]
        [SerializeField] Transform m_Contact;

        [Header("Events")]
        public UnityEvent onApplied = new UnityEvent();

        // From Tools/Blender/Sana/sana_models.py: the pad face is 3.5 mm above the backing.
        static readonly Vector3 k_DefaultContact = new Vector3(0f, 0.0035f, 0f);
        const int k_EnforceFrames = 3;

        XRGrabInteractable m_Grab;
        Rigidbody m_Body;
        Instrument m_Instrument;
        Transform m_LockParent;
        Vector3 m_LockLocalPos;
        Quaternion m_LockLocalRot;
        int m_EnforceFramesLeft;

        public Transform contact { get => m_Contact; set => m_Contact = value; }
        public bool isApplied { get; private set; }
        public Instrument instrument => m_Instrument;

        /// <summary>True while a hand (not a socket) is holding the bandage.</summary>
        public bool isHeldByHand => m_Instrument != null && m_Instrument.isHeld;

        /// <summary>
        /// <c>Time.unscaledTime</c> when a hand last let go of the bandage (a normal release, not a cancelled one),
        /// or negative infinity if no hand has let go of it yet. Used by <see cref="WoundDressing"/> to tell an
        /// intentional application from a bandage that was already lying on the wound.
        /// </summary>
        public float lastHandReleaseTime { get; private set; } = float.NegativeInfinity;

        /// <summary>The Contact point in this object's local space (a default if the empty is missing).</summary>
        public Vector3 contactLocal => m_Contact != null ? transform.InverseTransformPoint(m_Contact.position) : k_DefaultContact;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Body = GetComponent<Rigidbody>();
            m_Instrument = GetComponent<Instrument>();
            if (m_Contact == null) m_Contact = FindDeep(transform, "Contact");
            if (m_Contact == null) Debug.LogWarning("[BandageDressing] No 'Contact' empty; using the default pad height.", this);
            if (m_Instrument != null && m_Instrument.kind != InstrumentKind.Bandage)
                Debug.LogWarning($"[BandageDressing] Instrument kind is {m_Instrument.kind}, not Bandage; the wound socket will not accept it.", this);
            if (m_Grab == null) Debug.LogWarning("[BandageDressing] No XRGrabInteractable; the bandage cannot be carried or applied.", this);
        }

        void OnEnable()
        {
            if (m_Grab != null) m_Grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            if (m_Grab != null) m_Grab.selectExited.RemoveListener(OnSelectExited);
        }

        // A hand letting go is the only thing that arms the wound socket for this bandage.
        void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.isCanceled || !(args.interactorObject is XRBaseInputInteractor))
                return;

            lastHandReleaseTime = Time.unscaledTime;
        }

        /// <summary>
        /// Fixes the dressing at a world pose and parents it to <paramref name="parent"/>. Turning the grab
        /// interactable off ends any selection (hand or socket) through XRI itself, and stops it being grabbed again.
        /// </summary>
        internal void LockInPlace(Transform parent, Vector3 position, Quaternion rotation)
        {
            if (isApplied) return;
            isApplied = true;

            if (m_Grab != null) m_Grab.enabled = false;
            if (m_Body != null)
            {
                if (!m_Body.isKinematic)
                {
                    m_Body.linearVelocity = Vector3.zero;
                    m_Body.angularVelocity = Vector3.zero;
                }
                m_Body.isKinematic = true;
            }

            m_LockParent = parent;
            if (parent != null) transform.SetParent(parent, true);
            transform.SetPositionAndRotation(position, rotation);
            m_LockLocalPos = transform.localPosition;
            m_LockLocalRot = transform.localRotation;
            SyncBody();

            // XRI finishes a drop over the next frame(s); hold the final pose for a few frames whatever it does.
            m_EnforceFramesLeft = k_EnforceFrames;
            onApplied.Invoke();
        }

        void LateUpdate()
        {
            if (m_EnforceFramesLeft <= 0) return;
            m_EnforceFramesLeft--;
            if (m_Body != null && !m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
                m_Body.isKinematic = true;
            }
            if (m_LockParent != null && transform.parent != m_LockParent) transform.SetParent(m_LockParent, true);
            transform.SetLocalPositionAndRotation(m_LockLocalPos, m_LockLocalRot);
            SyncBody();
        }

        void SyncBody()
        {
            if (m_Body == null) return;
            m_Body.position = transform.position;
            m_Body.rotation = transform.rotation;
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
