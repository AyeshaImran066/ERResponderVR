using System.Collections.Generic;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// The wound on the patient, cleaned by dabbing it with pyodine-soaked cotton held in the forceps.
    /// The cotton ball is not an Instrument, so it cannot use an InstrumentSocket; this component plays
    /// the same role for it and gives the same kind of feedback as the team's SocketIndicator:
    /// a ring marker that is grey when idle, green while soaked cotton is on the wound, red for a moment
    /// when dry or used cotton is brought in (with a buzz and a double haptic buzz, and a message on
    /// <see cref="onWrongStep"/>), and hidden once the wound is clean. A correct dab gives a click and a
    /// short haptic pulse, marks that cotton ball Used, and after <see cref="requiredDabs"/> dabs the
    /// wound changes to its cleaned look and <see cref="onCleaned"/> fires.
    /// Week 3: a ball only dabs (or warns) while it really touches the skin: its lowest point must be within
    /// <see cref="contactTolerance"/> of the wound surface (the trigger box alone reaches 3 cm up). Which balls
    /// were just used or already warned about is still remembered until they leave the whole trigger box.
    /// This is the interaction point only; timing and the session record are kept by
    /// <see cref="TraumaBayProcedure"/> and SessionData, which listen to <see cref="onDabbed"/> and <see cref="onCleaned"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Trauma Bay/Wound Site")]
    public class WoundSite : MonoBehaviour
    {
        [Tooltip("The cleaning area (a trigger collider). Defaults to a collider on this object.")]
        [SerializeField] Collider m_Zone;
        [SerializeField] BodySite m_Site = BodySite.Wound;
        [Tooltip("Fresh soaked cotton balls needed to clean the wound.")]
        [SerializeField, Range(1, 5)] int m_RequiredDabs = 1;
        [Tooltip("Seconds the soaked cotton must touch the wound for one dab.")]
        [SerializeField, Range(0f, 3f)] float m_DabSeconds = 0.3f;
        [Tooltip("Only cotton held in the forceps counts (a ball dropped on the wound is ignored).")]
        [SerializeField] bool m_RequireForceps = true;
        [SerializeField] LayerMask m_CottonLayers = ~0;

        [Header("Contact (Week 3)")]
        [Tooltip("Count only cotton that touches the wound surface, not cotton anywhere in the trigger box.")]
        [SerializeField] bool m_RequireSurfaceContact = true;
        [Tooltip("Height of the wound surface above this object's pivot (metres, along its up axis).")]
        [SerializeField, Range(0f, 0.02f)] float m_SurfaceHeight = 0.0011f;
        [Tooltip("The bottom of the cotton ball may be up to this far above the surface (metres) and still count as touching.")]
        [SerializeField, Range(0.001f, 0.02f)] float m_ContactTolerance = 0.006f;

        [Header("Look")]
        [SerializeField] Renderer m_WoundRenderer;
        [SerializeField] Material m_CleanedMaterial;
        [Tooltip("Ring around the wound, coloured like the socket markers.")]
        [SerializeField] Renderer m_Marker;
        [SerializeField] Color m_IdleColor = new Color(0.62f, 0.64f, 0.67f);
        [SerializeField] Color m_ValidColor = new Color(0.20f, 0.80f, 0.30f);
        [SerializeField] Color m_WrongColor = new Color(0.90f, 0.18f, 0.15f);
        [SerializeField, Range(0.2f, 3f)] float m_WrongFlashSeconds = 0.8f;
        [Tooltip("Minimum gap between two wrong-step warnings, so resting dry cotton on the wound does not spam.")]
        [SerializeField, Range(0.5f, 5f)] float m_WrongCooldownSeconds = 1.5f;

        [Header("Audio (optional)")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_DabClip;
        [SerializeField] AudioClip m_WrongClip;

        [Header("Events")]
        public UnityEvent<CottonBall> onDabbed = new UnityEvent<CottonBall>();
        public UnityEvent onCleaned = new UnityEvent();
        [Tooltip("Same signature as SocketIndicator.onWrongInstrument, so a bedside box can show it.")]
        public SocketIndicator.MessageEvent onWrongStep = new SocketIndicator.MessageEvent();

        const float k_MessageSeconds = 6f;
        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        readonly List<CottonBall> m_InZone = new List<CottonBall>();     // everything in the trigger box
        readonly List<CottonBall> m_Touching = new List<CottonBall>();   // the part of m_InZone touching the surface
        readonly HashSet<CottonBall> m_Warned = new HashSet<CottonBall>();
        readonly HashSet<CottonBall> m_JustDabbed = new HashSet<CottonBall>();
        DwellTimer m_Dwell;
        MaterialPropertyBlock m_Block;
        Material[] m_DirtyMaterials;
        int m_Dabs;
        bool m_ValidHover;
        float m_WrongUntil = -1f;
        float m_NextWrongTime;

        public BodySite site => m_Site;
        public int dabs => m_Dabs;
        public int requiredDabs { get => m_RequiredDabs; set => m_RequiredDabs = Mathf.Max(1, value); }
        public bool isCleaned => m_Dabs >= m_RequiredDabs;

        public bool requireSurfaceContact { get => m_RequireSurfaceContact; set => m_RequireSurfaceContact = value; }
        public float contactTolerance { get => m_ContactTolerance; set => m_ContactTolerance = Mathf.Max(0.001f, value); }

        /// <summary>The middle of the wound surface, in world space.</summary>
        public Vector3 surfacePoint => transform.position + transform.up * m_SurfaceHeight;

        public Collider zone { get => m_Zone; set => m_Zone = value; }
        public Renderer woundRenderer { get => m_WoundRenderer; set => m_WoundRenderer = value; }
        public Material cleanedMaterial { get => m_CleanedMaterial; set => m_CleanedMaterial = value; }
        public Renderer marker { get => m_Marker; set => m_Marker = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip dabClip { get => m_DabClip; set => m_DabClip = value; }
        public AudioClip wrongClip { get => m_WrongClip; set => m_WrongClip = value; }

        void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            if (m_WoundRenderer != null) m_DirtyMaterials = m_WoundRenderer.sharedMaterials;
            if (m_Zone == null) m_Zone = GetComponent<Collider>();
            if (m_Zone != null && !m_Zone.isTrigger) m_Zone.isTrigger = true;
            if (m_Zone == null) Debug.LogWarning("[WoundSite] No cleaning zone collider; the wound cannot be cleaned.", this);
            if (m_WoundRenderer == null || m_CleanedMaterial == null)
                Debug.LogWarning("[WoundSite] Wound Renderer or Cleaned Material not assigned; the wound will not change colour when cleaned.", this);
            if (m_Marker == null) Debug.LogWarning("[WoundSite] Marker not assigned; there will be no grey/green/red ring.", this);
        }

        /// <summary>True if the cotton ball touches the wound surface (always true with Require Surface Contact off).</summary>
        public bool IsTouching(CottonBall cotton)
        {
            if (!m_RequireSurfaceContact) return true;
            if (cotton == null) return false;
            float bottom = Vector3.Dot(cotton.centre - surfacePoint, transform.up) - cotton.radius;
            return bottom <= m_ContactTolerance;
        }

        void OnEnable() => Refresh();

        void OnDisable() => m_Dwell.Reset();

        void Update()
        {
            if (m_WrongUntil > 0f && Time.time >= m_WrongUntil)
            {
                m_WrongUntil = -1f;
                Refresh();
            }
        }

        void FixedUpdate()
        {
            if (isCleaned) return;
            TraumaBayZone.FindCotton(m_Zone, m_CottonLayers, m_InZone);

            // Forget balls that have left the whole cleaning zone (the trigger box, not just surface contact):
            // a dry ball brought back warns again, and a ball that was just used here warns ("used") only if it
            // is taken away and brought back. Small hand movements that lift a ball off the skin but keep it in
            // the box do not reset this, so they never cause a false warning.
            if (m_Warned.Count > 0) m_Warned.RemoveWhere(c => c == null || !m_InZone.Contains(c));
            if (m_JustDabbed.Count > 0) m_JustDabbed.RemoveWhere(c => c == null || !m_InZone.Contains(c));

            // Week 3: only balls actually touching the surface may dab or give a new warning.
            m_Touching.Clear();
            foreach (var c in m_InZone)
                if (IsTouching(c)) m_Touching.Add(c);

            CottonBall prepared = null;
            CottonBall wrong = null;
            foreach (var c in m_Touching)
            {
                if (m_RequireForceps && !c.isClamped) continue;
                if (m_JustDabbed.Contains(c)) continue;   // counted once; not a wrong step while it is still lifting off
                if (c.isSoaked) { if (prepared == null) prepared = c; }
                else if (wrong == null) wrong = c;
            }

            if (wrong != null && !m_Warned.Contains(wrong)) Warn(wrong);

            bool hover = prepared != null;
            if (hover != m_ValidHover) { m_ValidHover = hover; Refresh(); }

            float t = m_Dwell.Tick(prepared, Time.fixedDeltaTime);
            if (prepared != null && t >= m_DabSeconds) Dab(prepared);
        }

        void Dab(CottonBall cotton)
        {
            m_Dwell.Reset();
            if (!cotton.MarkUsed()) return;   // only a soaked ball counts, so a ball can never count twice
            m_Dabs++;
            m_JustDabbed.Add(cotton);

            if (m_Audio != null && m_DabClip != null) m_Audio.PlayOneShot(m_DabClip);
            InstrumentFeedback.Pulse(HandOf(cotton), 0.6f, 0.1f);
            onDabbed.Invoke(cotton);

            if (isCleaned)
            {
                m_ValidHover = false;
                if (m_WoundRenderer != null && m_CleanedMaterial != null)
                {
                    var mats = new Material[Mathf.Max(1, m_WoundRenderer.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = m_CleanedMaterial;
                    m_WoundRenderer.sharedMaterials = mats;
                }
                onCleaned.Invoke();
            }
            Refresh();
        }

        void Warn(CottonBall cotton)
        {
            m_Warned.Add(cotton);
            if (Time.time < m_NextWrongTime) return;
            m_NextWrongTime = Time.time + m_WrongCooldownSeconds;
            m_WrongUntil = Time.time + m_WrongFlashSeconds;
            Refresh();

            if (m_Audio != null && m_WrongClip != null) m_Audio.PlayOneShot(m_WrongClip);
            InstrumentFeedback.DoubleBuzz(this, HandOf(cotton));
            string where = SocketIndicator.SiteName(m_Site);
            string message = cotton.isUsed
                ? $"That cotton ball has been used. Take a fresh one and dip it in the pyodine before cleaning the {where}."
                : $"Dip the cotton ball in the pyodine before cleaning the {where}.";
            onWrongStep.Invoke(message);
            StepPanelLink.Show(message, k_MessageSeconds);
        }

        static UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor HandOf(CottonBall cotton) =>
            cotton != null && cotton.clampedBy != null && cotton.clampedBy.instrument != null
                ? cotton.clampedBy.instrument.lastHand : null;

        void Refresh()
        {
            if (m_Marker == null) return;
            m_Marker.enabled = !isCleaned;
            if (isCleaned) return;

            Color c = m_WrongUntil > 0f ? m_WrongColor : (m_ValidHover ? m_ValidColor : m_IdleColor);
            m_Marker.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_BaseColor, c);
            m_Marker.SetPropertyBlock(m_Block);
        }

        /// <summary>Puts the wound back to dirty (for tests or a restarted scenario).</summary>
        public void ResetProgress()
        {
            m_Dabs = 0;
            if (m_WoundRenderer != null && m_DirtyMaterials != null) m_WoundRenderer.sharedMaterials = m_DirtyMaterials;
            m_Dwell.Reset();
            m_Warned.Clear();
            m_JustDabbed.Clear();
            Refresh();
        }

        void OnValidate()
        {
            m_RequiredDabs = Mathf.Max(1, m_RequiredDabs);
            m_DabSeconds = Mathf.Max(0f, m_DabSeconds);
            m_WrongFlashSeconds = Mathf.Max(0.05f, m_WrongFlashSeconds);
            m_WrongCooldownSeconds = Mathf.Max(0.05f, m_WrongCooldownSeconds);
            m_SurfaceHeight = Mathf.Max(0f, m_SurfaceHeight);
            m_ContactTolerance = Mathf.Max(0.001f, m_ContactTolerance);
        }
    }
}
