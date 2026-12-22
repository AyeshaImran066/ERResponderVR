using ERResponder.Feedback;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// Where the dressing goes on the wound. Sits next to the team's <see cref="InstrumentSocket"/>
    /// (Accepts = Bandage, Site = Wound), which does the snapping exactly as on the other patient sockets:
    /// the bandage only snaps once the user lets go of it.
    ///
    /// What this component adds:
    ///   - the socket stays switched off (<c>socketActive</c>) until the <see cref="WoundSite"/> is cleaned,
    ///     so the dressing cannot go on a dirty wound; bringing it in early is a wrong step (red outline,
    ///     buzz, double haptic buzz, a message on <see cref="onWrongStep"/> and the same message on the floating
    ///     step panel, which goes away once the wound is clean);
    ///   - the attach pose is worked out from the bandage's own Contact point, so the pad lies flat on the
    ///     wound, pad side down, along the wound's long axis (the hover preview shows that pose);
    ///   - after the snap, the next frame, the bandage is fixed in that exact pose and can no longer be grabbed
    ///     (<see cref="BandageDressing.LockInPlace"/>), and <see cref="onApplied"/> fires exactly once.
    ///
    /// Intentional application only. XRI keeps tracking whatever lies in the socket's trigger while the socket is
    /// off, so a bandage dropped on the wound before cleaning would otherwise be selected the moment the socket
    /// turns on. This component is registered on the socket as an XRI select and hover filter, which the
    /// Interaction Manager asks before any hover or selection, so such a bandage is never hovered or selected
    /// at all. A bandage passes only while a hand holds it (hover preview) or within
    /// <see cref="releaseWindowSeconds"/> after a hand let go of it, and only if that release came after the
    /// socket was switched on. The hand has to pick the bandage up again and let go near the wound.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InstrumentSocket))]
    [AddComponentMenu("ER Responder/Trauma Bay/Wound Dressing")]
    public class WoundDressing : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
    {
        [Tooltip("The wound this dressing covers. Defaults to the WoundSite on a parent.")]
        [SerializeField] WoundSite m_Wound;
        [Tooltip("The socket's attach transform; moved so the bandage's pad lands on the wound. Defaults to the socket's own.")]
        [SerializeField] Transform m_AttachPoint;
        [Tooltip("Gap between the pad and the wound surface (metres), so the two do not flicker through each other.")]
        [SerializeField, Range(0f, 0.005f)] float m_LiftAboveSurface = 0.0004f;
        [Tooltip("Minimum gap between two 'clean the wound first' warnings.")]
        [SerializeField, Range(0.5f, 5f)] float m_WrongCooldownSeconds = 1.5f;
        [Tooltip("After a hand lets go of the bandage, the socket may take it for this many seconds (real time). " +
                 "A bandage that was already lying in the socket when the wound became clean is never taken.")]
        [SerializeField, Range(0.1f, 2f)] float m_ReleaseWindowSeconds = DefaultReleaseWindowSeconds;

        [Header("Audio (optional)")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_AppliedClip;
        [SerializeField] AudioClip m_WrongClip;

        [Header("Events")]
        public UnityEvent<BandageDressing> onApplied = new UnityEvent<BandageDressing>();
        [Tooltip("Same signature as SocketIndicator.onWrongInstrument, so a bedside box can show it.")]
        public SocketIndicator.MessageEvent onWrongStep = new SocketIndicator.MessageEvent();

        public const string CleanFirstMessage = "Clean the wound first before applying the bandage.";

        /// <summary>1.5 s: Quest controllers let go more slowly than the simulator (0.5 s was too strict in testing).</summary>
        public const float DefaultReleaseWindowSeconds = 1.5f;

        const float k_MessageSeconds = 6f;

        InstrumentSocket m_Socket;
        BandageDressing m_Pending;
        BandageDressing m_Applied;
        BandageDressing m_Early;          // a bandage in the socket's trigger while the wound is not clean
        float m_EarlyReleaseSeen;         // its last hand release already dealt with
        float m_NextWrongTime;
        float m_ActivatedAt = float.PositiveInfinity;   // Time.unscaledTime the socket was last switched on

        public float releaseWindowSeconds { get => m_ReleaseWindowSeconds; set => m_ReleaseWindowSeconds = Mathf.Max(0.1f, value); }

        public WoundSite wound { get => m_Wound; set => m_Wound = value; }
        public Transform attachPoint { get => m_AttachPoint; set => m_AttachPoint = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip appliedClip { get => m_AppliedClip; set => m_AppliedClip = value; }
        public AudioClip wrongClip { get => m_WrongClip; set => m_WrongClip = value; }

        public InstrumentSocket socket => m_Socket != null ? m_Socket : (m_Socket = GetComponent<InstrumentSocket>());

        /// <summary>True once a dressing has been applied (it stays applied).</summary>
        public bool isApplied => m_Applied != null || m_Pending != null;

        /// <summary>The applied dressing, or null.</summary>
        public BandageDressing appliedDressing => m_Applied;

        /// <summary>True while the user is holding a bandage over the wound.</summary>
        public bool isBandageInHandNearby
        {
            get
            {
                foreach (var item in socket.interactablesHovered)
                {
                    var bandage = BandageOf(item?.transform);
                    if (bandage != null && bandage.isHeldByHand) return true;
                }
                return false;
            }
        }

        /// <summary>True while a bandage may snap: the wound is clean and nothing is on it yet.</summary>
        public bool isReady => m_Wound != null && m_Wound.isCleaned && !isApplied;

        void Awake()
        {
            m_Socket = GetComponent<InstrumentSocket>();
            if (m_Wound == null) m_Wound = GetComponentInParent<WoundSite>();
            if (m_AttachPoint == null) m_AttachPoint = m_Socket.attachTransform;
            else if (m_Socket.attachTransform != m_AttachPoint) m_Socket.attachTransform = m_AttachPoint;

            if (m_Wound == null) Debug.LogWarning("[WoundDressing] No WoundSite assigned or on a parent; the dressing can never be applied.", this);
            if (m_Socket.accepts != InstrumentKind.Bandage)
                Debug.LogWarning($"[WoundDressing] The socket accepts {m_Socket.accepts}; set Accepts to Bandage.", this);
            if (m_AttachPoint == null) Debug.LogWarning("[WoundDressing] No attach transform; the bandage will snap to the socket's pivot.", this);

            // Off until the wound is clean, so nothing snaps before then.
            m_Socket.socketActive = false;
        }

        void OnEnable()
        {
            var s = socket;
            s.hoverEntered.AddListener(OnHoverEntered);
            s.hoverExited.AddListener(OnHoverExited);
            s.selectEntered.AddListener(OnSelectEntered);
            s.selectFilters.Add(this);
            s.hoverFilters.Add(this);
        }

        void OnDisable()
        {
            var s = socket;
            s.hoverEntered.RemoveListener(OnHoverEntered);
            s.hoverExited.RemoveListener(OnHoverExited);
            s.selectEntered.RemoveListener(OnSelectEntered);
            s.selectFilters.Remove(this);
            s.hoverFilters.Remove(this);
        }

        void Update()
        {
            if (m_Pending != null) Lock();
            bool active = isReady;
            if (socket.socketActive != active)
            {
                socket.socketActive = active;
                if (active)
                {
                    m_ActivatedAt = Time.unscaledTime;
                    StepPanelLink.Hide();   // the wound is clean now: "clean first" no longer applies
                }
            }
            WatchEarlyRelease();
        }

        // ------------------------------------------------------------ XRI filters (asked before every hover / select)

        /// <summary>Filters run only while this component is enabled.</summary>
        public bool canProcess => isActiveAndEnabled;

        bool IXRSelectFilter.Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            // The manager re-checks this every frame to keep a selection: never drop a bandage already held.
            if (socket.IsSelecting(interactable)) return true;
            return IsIntentional(BandageOf(interactable?.transform));
        }

        bool IXRHoverFilter.Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
        {
            if (interactable is IXRSelectInteractable selectable && socket.IsSelecting(selectable)) return true;
            var bandage = BandageOf(interactable?.transform);
            return bandage == null || bandage.isHeldByHand || IsIntentional(bandage);
        }

        /// <summary>
        /// True if the socket may take this bandage now: a hand let go of it within the release window, after the
        /// socket was switched on. Anything that is not a bandage is left to InstrumentSocket's own kind check.
        /// </summary>
        bool IsIntentional(BandageDressing bandage)
        {
            if (bandage == null) return true;
            if (bandage.isApplied) return false;
            float released = bandage.lastHandReleaseTime;
            return released >= m_ActivatedAt && Time.unscaledTime - released <= m_ReleaseWindowSeconds;
        }

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            var bandage = BandageOf(args.interactableObject?.transform);
            if (bandage == null || isApplied) return;
            PlaceAttach(bandage);
            FeedbackService.ShowValid(bandage.gameObject, true);
        }

        void OnHoverExited(HoverExitEventArgs args)
        {
            var bandage = BandageOf(args.interactableObject?.transform);
            if (bandage != null) FeedbackService.ShowValid(bandage.gameObject, false);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (isApplied) return;
            var bandage = BandageOf(args.interactableObject?.transform);
            if (bandage == null || bandage.isApplied) return;
            if (m_Wound == null || !m_Wound.isCleaned) return;   // cannot happen while the socket is off; never complete on a dirty wound

            // Fix it in place next frame, outside XRI's select event.
            m_Pending = bandage;
            PlaceAttach(bandage);
            FeedbackService.ShowValid(bandage.gameObject, false);
        }

        void Lock()
        {
            var bandage = m_Pending;
            m_Pending = null;
            if (bandage == null) return;   // destroyed in between
            m_Applied = bandage;
            socket.socketActive = false;

            TargetPose(bandage, out var pos, out var rot);
            bandage.LockInPlace(m_Wound.transform, pos, rot);

            if (m_Audio != null && m_AppliedClip != null) m_Audio.PlayOneShot(m_AppliedClip);
            if (bandage.instrument != null) InstrumentFeedback.Pulse(bandage.instrument.lastHand, 0.6f, 0.1f);
            onApplied.Invoke(bandage);
        }

        // The socket's trigger sees the bandage even while the socket is off: that is the "too early" cue.
        // Only a bandage the user is holding, or has just let go of, is an attempt to apply it.
        void OnTriggerEnter(Collider other)
        {
            if (isApplied || m_Wound == null || m_Wound.isCleaned) return;
            var bandage = BandageOf(other.transform);
            var instrument = bandage != null ? bandage.instrument : null;
            if (instrument == null || instrument.kind != InstrumentKind.Bandage) return;
            m_Early = bandage;
            m_EarlyReleaseSeen = bandage.lastHandReleaseTime;

            bool attempt = bandage.isHeldByHand || Time.unscaledTime - bandage.lastHandReleaseTime <= m_ReleaseWindowSeconds;
            if (!attempt || Time.time < m_NextWrongTime) return;
            m_NextWrongTime = Time.time + m_WrongCooldownSeconds;

            if (m_Audio != null && m_WrongClip != null) m_Audio.PlayOneShot(m_WrongClip);
            FeedbackService.WrongStep(instrument.gameObject, instrument.lastHand, playSound: false);
            onWrongStep.Invoke(CleanFirstMessage);
            StepPanelLink.Show(CleanFirstMessage, k_MessageSeconds);   // after the listeners, so this text is the one shown
        }

        void OnTriggerExit(Collider other)
        {
            if (m_Early != null && BandageOf(other.transform) == m_Early) m_Early = null;
        }

        // Letting go over a wound that is still dirty: show the message again (the first one may have timed out).
        // It is the same attempt, so it is not counted as a second wrong step.
        void WatchEarlyRelease()
        {
            if (m_Early == null) return;
            if (isApplied || m_Wound == null || m_Wound.isCleaned) { m_Early = null; return; }
            if (m_Early.lastHandReleaseTime <= m_EarlyReleaseSeen) return;
            m_EarlyReleaseSeen = m_Early.lastHandReleaseTime;
            StepPanelLink.Show(CleanFirstMessage, k_MessageSeconds);
        }

        /// <summary>
        /// The bandage root pose that puts its Contact point just above the middle of the wound with the pad facing
        /// down into it (the bandage turned over about the wound's X axis, so its long side follows the wound's).
        /// </summary>
        public void TargetPose(BandageDressing bandage, out Vector3 position, out Quaternion rotation)
        {
            var w = m_Wound != null ? m_Wound.transform : transform;
            Vector3 surface = m_Wound != null ? m_Wound.surfacePoint : w.position;
            Vector3 contact = bandage != null ? Vector3.Scale(bandage.transform.lossyScale, bandage.contactLocal) : new Vector3(0f, 0.0035f, 0f);
            // The pad is on the bandage's +Y side as modelled (Contact above the backing), so it is turned over.
            // If an import ever puts the Contact on the underside, the pad already faces down: no turn.
            bool padOnTop = contact.y > 0.0005f;
            rotation = padOnTop ? w.rotation * Quaternion.Euler(180f, 0f, 0f) : w.rotation;
            position = surface + w.up * m_LiftAboveSurface - rotation * contact;
        }

        void PlaceAttach(BandageDressing bandage)
        {
            if (m_AttachPoint == null) return;
            TargetPose(bandage, out var pos, out var rot);
            m_AttachPoint.SetPositionAndRotation(pos, rot);
        }

        static BandageDressing BandageOf(Transform t) => t != null ? t.GetComponentInParent<BandageDressing>() : null;

        void OnValidate()
        {
            m_LiftAboveSurface = Mathf.Max(0f, m_LiftAboveSurface);
            m_WrongCooldownSeconds = Mathf.Max(0.05f, m_WrongCooldownSeconds);
            m_ReleaseWindowSeconds = Mathf.Max(0.1f, m_ReleaseWindowSeconds);
        }
    }
}
