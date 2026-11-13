using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Feedback for one snap socket. A small marker shows where the socket is: grey when idle,
    /// green while the right instrument is close enough to snap, red for a moment when the wrong
    /// one is brought in, and hidden once the socket is filled. A correct snap gives a click and a
    /// short haptic pulse; a wrong instrument gives a buzz sound and a double haptic buzz.
    /// </summary>
    [RequireComponent(typeof(InstrumentSocket))]
    [AddComponentMenu("ER Responder/Socket Indicator")]
    public class SocketIndicator : MonoBehaviour
    {
        [System.Serializable] public class MessageEvent : UnityEvent<string> { }

        [SerializeField] Renderer m_Marker;
        [SerializeField] Color m_IdleColor = new Color(0.62f, 0.64f, 0.67f);
        [SerializeField] Color m_ValidColor = new Color(0.20f, 0.80f, 0.30f);
        [SerializeField] Color m_WrongColor = new Color(0.90f, 0.18f, 0.15f);
        [SerializeField, Range(0.2f, 3f)] float m_WrongFlashSeconds = 0.8f;
        [Tooltip("Minimum gap between two wrong-instrument warnings, so resting an instrument nearby does not spam.")]
        [SerializeField, Range(0.5f, 5f)] float m_WrongCooldownSeconds = 1.5f;

        [Header("Audio (optional)")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_SnapClip;
        [SerializeField] AudioClip m_WrongClip;

        [Header("Events")]
        public UnityEvent onSnapped = new UnityEvent();
        public MessageEvent onWrongInstrument = new MessageEvent();

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        InstrumentSocket m_Socket;
        MaterialPropertyBlock m_Block;
        bool m_ValidHover;
        float m_WrongUntil = -1f;
        float m_NextWrongTime;

        public Renderer marker { get => m_Marker; set => m_Marker = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip snapClip { get => m_SnapClip; set => m_SnapClip = value; }
        public AudioClip wrongClip { get => m_WrongClip; set => m_WrongClip = value; }

        void Awake()
        {
            m_Socket = GetComponent<InstrumentSocket>();
            m_Block = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            m_Socket.hoverEntered.AddListener(OnHoverEntered);
            m_Socket.hoverExited.AddListener(OnHoverExited);
            m_Socket.selectEntered.AddListener(OnSelectEntered);
            m_Socket.selectExited.AddListener(OnSelectExited);
            Refresh();
        }

        void OnDisable()
        {
            m_Socket.hoverEntered.RemoveListener(OnHoverEntered);
            m_Socket.hoverExited.RemoveListener(OnHoverExited);
            m_Socket.selectEntered.RemoveListener(OnSelectEntered);
            m_Socket.selectExited.RemoveListener(OnSelectExited);
        }

        void Update()
        {
            if (m_WrongUntil > 0f && Time.time >= m_WrongUntil)
            {
                m_WrongUntil = -1f;
                Refresh();
            }
        }

        void OnHoverEntered(HoverEnterEventArgs args) { m_ValidHover = true; Refresh(); }

        void OnHoverExited(HoverExitEventArgs args) { m_ValidHover = m_Socket.hasHover; Refresh(); }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            Refresh();
            if (m_Audio != null && m_SnapClip != null) m_Audio.PlayOneShot(m_SnapClip);
            var instrument = args.interactableObject?.transform.GetComponentInParent<Instrument>();
            if (instrument != null) InstrumentFeedback.Pulse(instrument.lastHand, 0.6f, 0.1f);
            onSnapped.Invoke();
        }

        void OnSelectExited(SelectExitEventArgs args) => Refresh();

        // The socket's trigger collider also sees instruments it will not accept; that is the wrong-instrument cue.
        void OnTriggerEnter(Collider other)
        {
            if (m_Socket == null || m_Socket.isFilled || m_Socket.accepts == InstrumentKind.None) return;
            if (Time.time < m_NextWrongTime) return;

            var instrument = other.GetComponentInParent<Instrument>();
            if (instrument == null || instrument.kind == m_Socket.accepts) return;

            m_NextWrongTime = Time.time + m_WrongCooldownSeconds;
            m_WrongUntil = Time.time + m_WrongFlashSeconds;
            Refresh();

            if (m_Audio != null && m_WrongClip != null) m_Audio.PlayOneShot(m_WrongClip);
            InstrumentFeedback.DoubleBuzz(this, instrument.lastHand);
            onWrongInstrument.Invoke($"The {instrument.displayName} does not go on the {SiteName(m_Socket.site)}.");
        }

        void Refresh()
        {
            if (m_Marker == null) return;
            bool filled = m_Socket != null && m_Socket.isFilled;
            m_Marker.enabled = !filled;
            if (filled) return;

            Color c = m_WrongUntil > 0f ? m_WrongColor : (m_ValidHover ? m_ValidColor : m_IdleColor);
            m_Marker.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_BaseColor, c);
            m_Marker.SetPropertyBlock(m_Block);
        }

        public static string SiteName(BodySite site)
        {
            switch (site)
            {
                case BodySite.Fingertip: return "fingertip";
                case BodySite.UpperArm: return "upper arm";
                case BodySite.Chest: return "chest";
                case BodySite.Wrist: return "wrist";
                case BodySite.Eyes: return "eyes";
                case BodySite.Wound: return "wound";
                default: return "patient";
            }
        }
    }
}
