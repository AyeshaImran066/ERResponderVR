using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// The disposal area of the clinical waste bin. Put it on the bin's DisposalZone (a trigger BoxCollider).
    /// A cotton ball is disposed of when the forceps let go of it with its centre inside that box: it is
    /// marked disposed once (<see cref="CottonBall.MarkDisposed"/>), gets a click and a short haptic pulse,
    /// and is deactivated at the end of the frame (never destroyed, so nothing that still refers to it breaks).
    ///
    /// The rule is "released inside the zone", checked once at the moment of release. So:
    ///   - a ball let go outside the bin is never disposed, even if it later rolls or falls into it;
    ///   - holding a ball over the bin does nothing until the trigger is released;
    ///   - a ball can only be disposed of once, so there are never duplicate disposal events.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    [AddComponentMenu("ER Responder/Trauma Bay/Clinical Waste Zone")]
    public class ClinicalWasteZone : MonoBehaviour
    {
        [Tooltip("The disposal area. Defaults to the BoxCollider on this object.")]
        [SerializeField] BoxCollider m_Zone;
        [Tooltip("Only used cotton is accepted. Off: any cotton ball let go in the bin is thrown away.")]
        [SerializeField] bool m_OnlyUsedCotton;
        [Tooltip("Hide disposed cotton. Off: it stays in the bin as a physics object but can no longer be picked up.")]
        [SerializeField] bool m_DeactivateDisposed = true;

        [Header("Feedback (optional)")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_DisposeClip;

        [Header("Events")]
        public UnityEvent<CottonBall> onDisposed = new UnityEvent<CottonBall>();

        CottonBall m_PendingHide;
        int m_Disposed;

        public BoxCollider zone { get => m_Zone; set => m_Zone = value; }
        public bool onlyUsedCotton { get => m_OnlyUsedCotton; set => m_OnlyUsedCotton = value; }
        public bool deactivateDisposed { get => m_DeactivateDisposed; set => m_DeactivateDisposed = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip disposeClip { get => m_DisposeClip; set => m_DisposeClip = value; }

        /// <summary>Cotton balls disposed of in this bin so far.</summary>
        public int disposedCount => m_Disposed;

        void Awake()
        {
            if (m_Zone == null) m_Zone = GetComponent<BoxCollider>();
            // Must not be solid, or it would stop the cotton (and the forceps) entering the bin.
            if (m_Zone != null && !m_Zone.isTrigger) m_Zone.isTrigger = true;
            if (m_Zone == null) Debug.LogWarning("[ClinicalWasteZone] No BoxCollider for the disposal area; nothing can be disposed of.", this);
        }

        void OnEnable() => ForcepsClamp.cottonReleased += OnCottonReleased;

        void OnDisable()
        {
            ForcepsClamp.cottonReleased -= OnCottonReleased;
            // Leaving the scene: do not change other objects' active state while they may be unloading.
            m_PendingHide = null;
        }

        void OnValidate()
        {
            if (m_Zone == null) m_Zone = GetComponent<BoxCollider>();
        }

        void OnCottonReleased(ForcepsClamp forceps, CottonBall cotton)
        {
            // Inactive balls are being released because they (or the scene) are switching off: not a disposal.
            if (cotton == null || cotton.isDisposed || !cotton.isActiveAndEnabled) return;
            if (!Contains(cotton.centre)) return;
            if (m_OnlyUsedCotton && !cotton.isUsed) return;
            Dispose(cotton, forceps != null && forceps.instrument != null ? forceps.instrument.lastHand : null);
        }

        /// <summary>True if <paramref name="worldPoint"/> is inside the disposal box (exact, rotation and scale aware).</summary>
        public bool Contains(Vector3 worldPoint)
        {
            if (m_Zone == null || !m_Zone.enabled || !m_Zone.gameObject.activeInHierarchy) return false;
            Vector3 local = m_Zone.transform.InverseTransformPoint(worldPoint) - m_Zone.center;
            Vector3 half = m_Zone.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        void Dispose(CottonBall cotton, UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor hand)
        {
            if (!cotton.MarkDisposed()) return;
            m_Disposed++;

            var body = cotton.body;
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            if (m_Audio != null && m_DisposeClip != null) m_Audio.PlayOneShot(m_DisposeClip);
            InstrumentFeedback.Pulse(hand, 0.4f, 0.06f);
            onDisposed.Invoke(cotton);

            // Not inside the forceps' release callback: hide it once every listener has seen the ball.
            if (m_DeactivateDisposed)
            {
                HidePending();
                m_PendingHide = cotton;
            }
        }

        void LateUpdate() => HidePending();

        void HidePending()
        {
            var cotton = m_PendingHide;
            m_PendingHide = null;
            if (cotton != null) cotton.gameObject.SetActive(false);
        }
    }
}
