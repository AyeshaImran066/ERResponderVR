using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Penlight. Grip picks it up; each trigger pull switches the beam on or off.
    /// The beam is a narrow spot light (no shadows) from the tip along the tip's forward axis.
    /// Patient eyes ask <see cref="AnyIlluminates"/> whether a lit penlight is shining into them.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    [AddComponentMenu("ER Responder/Penlight")]
    public class Penlight : MonoBehaviour
    {
        [System.Serializable] public class ToggleEvent : UnityEvent<bool> { }

        [SerializeField] Transform m_Tip;
        [SerializeField] Light m_Light;
        [SerializeField] Renderer m_Lens;
        [SerializeField] Material m_LensOff;
        [SerializeField] Material m_LensOn;

        [Header("Beam")]
        [SerializeField, Range(0.1f, 2f)] float m_Range = 0.6f;
        [Tooltip("Half-angle of the cone that counts as 'shining into' something.")]
        [SerializeField, Range(2f, 45f)] float m_HalfAngle = 14f;
        [SerializeField] bool m_StartOn;

        [Header("Feedback")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_ClickClip;

        public ToggleEvent onToggled = new ToggleEvent();

        static readonly List<Penlight> s_Lit = new List<Penlight>();

        XRGrabInteractable m_Grab;
        Instrument m_Instrument;
        bool m_On;

        public Transform tip { get => m_Tip; set => m_Tip = value; }
        public Light beamLight { get => m_Light; set => m_Light = value; }
        public Renderer lens { get => m_Lens; set => m_Lens = value; }
        public Material lensOff { get => m_LensOff; set => m_LensOff = value; }
        public Material lensOn { get => m_LensOn; set => m_LensOn = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip clickClip { get => m_ClickClip; set => m_ClickClip = value; }
        public float range { get => m_Range; set => m_Range = value; }
        public float halfAngle { get => m_HalfAngle; set => m_HalfAngle = value; }

        public bool isOn => m_On;

        Transform beamOrigin => m_Tip != null ? m_Tip : transform;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Instrument = GetComponent<Instrument>();
            Apply(m_StartOn, false);
        }

        void OnEnable()
        {
            m_Grab.activated.AddListener(OnActivated);
            if (m_On && !s_Lit.Contains(this)) s_Lit.Add(this);
        }

        void OnDisable()
        {
            m_Grab.activated.RemoveListener(OnActivated);
            s_Lit.Remove(this);
        }

        void OnActivated(ActivateEventArgs args) => Toggle();

        public void Toggle() => SetOn(!m_On);

        public void SetOn(bool on)
        {
            if (on == m_On) return;
            Apply(on, true);
        }

        void Apply(bool on, bool withFeedback)
        {
            m_On = on;
            if (m_Light != null)
            {
                m_Light.enabled = on;
                m_Light.range = m_Range * 1.5f;
                m_Light.spotAngle = m_HalfAngle * 2f + 6f;
            }
            if (m_Lens != null)
            {
                var mat = on ? m_LensOn : m_LensOff;
                if (mat != null) m_Lens.sharedMaterial = mat;
            }

            s_Lit.Remove(this);
            if (on && isActiveAndEnabled) s_Lit.Add(this);

            if (!withFeedback) return;
            if (m_Audio != null && m_ClickClip != null) m_Audio.PlayOneShot(m_ClickClip, 0.5f);
            if (m_Instrument != null) InstrumentFeedback.Pulse(m_Instrument.lastHand, 0.25f, 0.03f);
            onToggled.Invoke(on);
        }

        /// <summary>
        /// True if this penlight is on and shining onto <paramref name="point"/>, a surface facing
        /// <paramref name="surfaceNormal"/> (so light from behind the head doesn't count).
        /// </summary>
        public bool Illuminates(Vector3 point, Vector3 surfaceNormal)
        {
            if (!m_On) return false;
            var origin = beamOrigin;
            Vector3 toPoint = point - origin.position;
            float distance = toPoint.magnitude;
            if (distance < 1e-4f || distance > m_Range) return false;
            Vector3 dir = toPoint / distance;
            if (Vector3.Angle(origin.forward, dir) > m_HalfAngle) return false;
            return Vector3.Dot(surfaceNormal.normalized, -dir) > 0.2f;
        }

        /// <summary>True if any switched-on penlight is shining onto the point.</summary>
        public static bool AnyIlluminates(Vector3 point, Vector3 surfaceNormal)
        {
            for (int i = 0; i < s_Lit.Count; i++)
                if (s_Lit[i] != null && s_Lit[i].Illuminates(point, surfaceNormal)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Lit.Clear();
    }
}
