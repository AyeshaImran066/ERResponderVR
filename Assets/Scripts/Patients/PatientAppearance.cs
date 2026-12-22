using UnityEngine;

namespace ERResponder.Patients
{
    /// <summary>
    /// Gives each patient their own look from one shared prefab: face, skin tone, hair colour and style,
    /// beard, eye colour and gown colour, picked from the patient id (P1 to P5 each look different).
    /// Only per-renderer colours and render toggles change, nothing is saved into the scenes, so it
    /// works the same in every room. Set Look to a number to pick one by hand.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Patient Appearance")]
    public class PatientAppearance : MonoBehaviour
    {
        [SerializeField] PatientVitals m_Patient;
        [Tooltip("-1 picks the look from the patient id.")]
        [SerializeField] int m_Look = -1;
        [SerializeField] Renderer[] m_Skin = new Renderer[0];
        [SerializeField] Renderer[] m_Lips = new Renderer[0];
        [SerializeField] Renderer[] m_Hair = new Renderer[0];
        [SerializeField] Renderer[] m_Gown = new Renderer[0];
        [SerializeField] Renderer[] m_Iris = new Renderer[0];
        [SerializeField] Renderer[] m_LongHair = new Renderer[0];
        [SerializeField] Renderer[] m_Beard = new Renderer[0];
        [Tooltip("Parts of the man's head and hair; hidden on patients who use the woman's.")]
        [SerializeField] Renderer[] m_Male = new Renderer[0];
        [SerializeField] Renderer[] m_Female = new Renderer[0];

        struct Look
        {
            public Color skin, hair, gown, iris; public bool female, beard;
            public Look(string skin, string hair, string gown, string iris, bool female, bool beard)
            {
                ColorUtility.TryParseHtmlString(skin, out this.skin);
                ColorUtility.TryParseHtmlString(hair, out this.hair);
                ColorUtility.TryParseHtmlString(gown, out this.gown);
                ColorUtility.TryParseHtmlString(iris, out this.iris);
                this.female = female; this.beard = beard;
            }
        }

        // One look per patient id P1..P6, then repeating.
        static readonly Look[] k_Looks =
        {
            new Look("#C68E6A", "#1B1410", "#9EC3DE", "#4A2E1C", false, false), // P1
            new Look("#8D5A3B", "#2B2622", "#A8D0C2", "#3A2416", false, true),  // P2
            new Look("#E2B59A", "#3B2A1E", "#C3B8E0", "#5C7A3A", true,  false), // P3
            new Look("#A86F4C", "#57483D", "#9EC3DE", "#3F2A1A", false, false), // P4
            new Look("#6B4129", "#120E0C", "#B9D7EC", "#2C1B10", true,  false), // P5
            new Look("#D9A27E", "#8A8580", "#A8D0C2", "#4D6E8A", false, true),  // P6
        };

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock m_Block;

        public PatientVitals patient { get => m_Patient; set => m_Patient = value; }
        public int look { get => m_Look; set { m_Look = value; Apply(); } }

        public void SetRenderers(Renderer[] skin, Renderer[] lips, Renderer[] hair, Renderer[] gown, Renderer[] iris,
                                 Renderer[] longHair, Renderer[] beard)
        {
            m_Skin = skin; m_Lips = lips; m_Hair = hair; m_Gown = gown; m_Iris = iris; m_LongHair = longHair; m_Beard = beard;
        }

        public void SetHeads(Renderer[] male, Renderer[] female) { m_Male = male; m_Female = female; }

        /// <summary>The look in use: from Look, or from the digits of the patient id.</summary>
        public int lookIndex
        {
            get
            {
                if (m_Look >= 0) return m_Look % k_Looks.Length;
                var p = m_Patient != null ? m_Patient : GetComponent<PatientVitals>();
                string id = p != null && p.profile != null ? p.profile.patientId : null;
                if (string.IsNullOrEmpty(id)) return 0;
                int digits = 0, hash = 17;
                foreach (char c in id)
                {
                    if (char.IsDigit(c)) digits = digits * 10 + (c - '0');
                    hash = hash * 31 + c;
                }
                int i = digits > 0 ? digits - 1 : Mathf.Abs(hash);
                return i % k_Looks.Length;
            }
        }

        void OnEnable() => Apply();
        void Start() => Apply();
#if UNITY_EDITOR
        void OnValidate() => Apply();
#endif

        public void Apply()
        {
            if (m_Block == null) m_Block = new MaterialPropertyBlock();
            var l = k_Looks[lookIndex];
            Tint(m_Skin, l.skin);
            Tint(m_Lips, Color.Lerp(l.skin, new Color(0.55f, 0.25f, 0.25f), 0.45f));
            Tint(m_Hair, l.hair);
            Tint(m_LongHair, l.hair);
            Tint(m_Beard, l.hair);
            Tint(m_Gown, l.gown);
            Tint(m_Iris, l.iris);
            // forceRenderingOff is not saved, so the scenes stay untouched.
            foreach (var r in m_Male) if (r != null) r.forceRenderingOff = l.female;
            foreach (var r in m_Female) if (r != null) r.forceRenderingOff = !l.female;
            foreach (var r in m_LongHair) if (r != null) r.forceRenderingOff = !l.female;
            foreach (var r in m_Beard) if (r != null) r.forceRenderingOff = !l.beard;
        }

        void Tint(Renderer[] renderers, Color c)
        {
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(k_BaseColor, c);
                r.SetPropertyBlock(m_Block);
            }
        }
    }
}
