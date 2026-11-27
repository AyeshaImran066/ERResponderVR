using ERResponder.Core;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.Patients
{
    /// <summary>
    /// The patient's eyes. Each eye is a transform whose up axis (+Y) is the gaze direction, with a
    /// pupil disc child that this script scales. Reactive pupils constrict while a switched-on
    /// penlight shines into the eye and relax when it moves away; fixed dilated pupils never change.
    /// Holding the light on the eyes for <see cref="m_CheckSeconds"/> raises a pupils-checked event.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Patient Eyes")]
    public class PatientEyes : MonoBehaviour
    {
        [System.Serializable] public class CheckedEvent : UnityEvent<bool> { }

        [SerializeField] PatientVitals m_Patient;
        [Tooltip("Eye roots. Up (+Y) is where the eye looks.")]
        [SerializeField] Transform[] m_Eyes = new Transform[0];
        [Tooltip("Pupil discs, one per eye, scaled on X and Z.")]
        [SerializeField] Transform[] m_Pupils = new Transform[0];

        [Header("Pupil diameter (m)")]
        [SerializeField] float m_NormalDiameter = 0.0042f;
        [SerializeField] float m_ConstrictedDiameter = 0.0020f;
        [SerializeField] float m_DilatedDiameter = 0.0078f;

        [Header("Timing")]
        [Tooltip("How fast reactive pupils constrict under light (per second, exponential).")]
        [SerializeField] float m_ConstrictRate = 9f;
        [Tooltip("How fast they relax again in the dark.")]
        [SerializeField] float m_RelaxRate = 2f;
        [Tooltip("Seconds of light on the eyes before the check counts.")]
        [SerializeField] float m_CheckSeconds = 0.6f;

        public CheckedEvent onPupilsChecked = new CheckedEvent();

        float m_Diameter;
        float m_LitTime;
        bool m_ReportedThisLight;

        public PatientVitals patient { get => m_Patient; set => m_Patient = value; }
        public Transform[] eyes { get => m_Eyes; set => m_Eyes = value; }
        public Transform[] pupils { get => m_Pupils; set => m_Pupils = value; }

        /// <summary>Current pupil diameter in metres.</summary>
        public float pupilDiameter => m_Diameter;
        public float normalDiameter => m_NormalDiameter;
        public float constrictedDiameter => m_ConstrictedDiameter;
        public float dilatedDiameter => m_DilatedDiameter;

        /// <summary>True while a penlight is shining into at least one eye.</summary>
        public bool isLit { get; private set; }

        bool reactive => m_Patient == null || m_Patient.pupilState == PupilState.Reactive;

        void Awake()
        {
            if (m_Patient == null) m_Patient = GetComponentInParent<PatientVitals>();
        }

        void Start()
        {
            m_Diameter = reactive ? m_NormalDiameter : m_DilatedDiameter;
            Apply();
        }

        void Update()
        {
            isLit = false;
            foreach (var eye in m_Eyes)
                if (eye != null && Penlight.AnyIlluminates(eye.position, eye.up)) { isLit = true; break; }

            float target = reactive ? (isLit ? m_ConstrictedDiameter : m_NormalDiameter) : m_DilatedDiameter;
            float rate = target < m_Diameter ? m_ConstrictRate : m_RelaxRate;
            m_Diameter = Mathf.Lerp(m_Diameter, target, 1f - Mathf.Exp(-rate * Time.deltaTime));
            Apply();

            if (isLit)
            {
                m_LitTime += Time.deltaTime;
                if (!m_ReportedThisLight && m_LitTime >= m_CheckSeconds)
                {
                    m_ReportedThisLight = true;
                    onPupilsChecked.Invoke(reactive);
                    SessionEvents.RaisePupilsChecked(m_Patient, reactive);
                }
            }
            else
            {
                m_LitTime = 0f;
                m_ReportedThisLight = false;
            }
        }

        void Apply()
        {
            foreach (var p in m_Pupils)
            {
                if (p == null) continue;
                var s = p.localScale;
                p.localScale = new Vector3(m_Diameter, s.y, m_Diameter);
            }
        }
    }
}
