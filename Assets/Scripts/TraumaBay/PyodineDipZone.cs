using System.Collections.Generic;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// The dipping area of the pyodine bowl. Put it on the bowl's DipZone (a trigger BoxCollider; its
    /// size and position are the configurable dipping area). A dry cotton ball held in the forceps that
    /// stays in the zone for <see cref="soakSeconds"/> becomes Soaked and turns pyodine brown.
    /// A ball soaks only once, so dipping again, or holding it in the bowl, does nothing more.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    [AddComponentMenu("ER Responder/Trauma Bay/Pyodine Dip Zone")]
    public class PyodineDipZone : MonoBehaviour
    {
        [Tooltip("The dipping area. Defaults to the collider on this object.")]
        [SerializeField] Collider m_Zone;
        [Tooltip("Seconds the cotton must stay in the pyodine to soak. 0 = as soon as it touches.")]
        [SerializeField, Range(0f, 3f)] float m_SoakSeconds = 0.4f;
        [Tooltip("Only cotton held in the forceps soaks (a ball dropped into the bowl stays dry).")]
        [SerializeField] bool m_RequireForceps = true;
        [SerializeField] LayerMask m_CottonLayers = ~0;

        [Header("Feedback (optional)")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_SoakClip;

        [Header("Events")]
        public UnityEvent<CottonBall> onSoaked = new UnityEvent<CottonBall>();

        readonly List<CottonBall> m_InZone = new List<CottonBall>();
        DwellTimer m_Dwell;

        public Collider zone { get => m_Zone; set => m_Zone = value; }
        public float soakSeconds { get => m_SoakSeconds; set => m_SoakSeconds = Mathf.Max(0f, value); }
        public bool requireForceps { get => m_RequireForceps; set => m_RequireForceps = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip soakClip { get => m_SoakClip; set => m_SoakClip = value; }

        void Awake()
        {
            if (m_Zone == null) m_Zone = GetComponent<Collider>();
            // The zone must not be solid, or it would push the cotton out of the bowl.
            if (m_Zone != null && !m_Zone.isTrigger) m_Zone.isTrigger = true;
        }

        void OnDisable() => m_Dwell.Reset();

        void OnValidate()
        {
            m_SoakSeconds = Mathf.Max(0f, m_SoakSeconds);
            if (m_Zone == null) m_Zone = GetComponent<Collider>();
        }

        void FixedUpdate()
        {
            TraumaBayZone.FindCotton(m_Zone, m_CottonLayers, m_InZone);

            CottonBall candidate = null;
            foreach (var c in m_InZone)
            {
                if (!c.isDry) continue;
                if (m_RequireForceps && !c.isClamped) continue;
                candidate = c;
                break;
            }

            float t = m_Dwell.Tick(candidate, Time.fixedDeltaTime);
            if (candidate == null || t < m_SoakSeconds) return;

            if (candidate.Soak())
            {
                if (m_Audio != null && m_SoakClip != null) m_Audio.PlayOneShot(m_SoakClip);
                var hand = candidate.clampedBy != null && candidate.clampedBy.instrument != null
                    ? candidate.clampedBy.instrument.lastHand : null;
                InstrumentFeedback.Pulse(hand, 0.3f, 0.06f);
                onSoaked.Invoke(candidate);
            }
            m_Dwell.Reset();
        }
    }
}
