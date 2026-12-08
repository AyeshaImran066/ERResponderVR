using ERResponder.Patients;
using UnityEngine;

namespace ERResponder.Environment
{
    /// <summary>
    /// Patient breathing as a 3D sound at the patient's mouth, at the breathing rate from the
    /// patient's vitals. Fast breathing is played a little quicker; irregular breathing varies
    /// the gap between breaths. The chest rises and falls slightly with each breath.
    /// </summary>
    [AddComponentMenu("ER Responder/Patient Breathing")]
    public class PatientBreathing : MonoBehaviour
    {
        [SerializeField] PatientVitals m_Patient;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_BreathClip;
        [SerializeField, Range(0f, 1f)] float m_Volume = 0.5f;
        [Tooltip("Optional: the chest, scaled up a little on each breath.")]
        [SerializeField] Transform m_Chest;
        [SerializeField, Range(0f, 0.1f)] float m_ChestRise = 0.04f;

        float m_NextBreath;
        float m_BreathStart = -10f;
        float m_BreathLength = 2.75f;
        Vector3 m_ChestRest;

        public PatientVitals patient { get => m_Patient; set => m_Patient = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip breathClip { get => m_BreathClip; set => m_BreathClip = value; }
        public Transform chest { get => m_Chest; set => m_Chest = value; }

        /// <summary>Number of breaths so far (for tests).</summary>
        public int breaths { get; private set; }

        void Start()
        {
            if (m_Patient == null) m_Patient = GetComponentInParent<PatientVitals>();
            if (m_Chest != null) m_ChestRest = m_Chest.localScale;
            m_NextBreath = Time.time + Random.Range(0f, Interval());
        }

        float Interval()
        {
            float rate = Mathf.Max(4, m_Patient != null ? m_Patient.respiratoryRate : 16);
            float gap = 60f / rate;
            if (m_Patient != null && m_Patient.irregularBreathing) gap *= Random.Range(0.6f, 1.6f);
            return gap;
        }

        void Update()
        {
            if (Time.time >= m_NextBreath)
            {
                m_NextBreath = Time.time + Interval();
                Breathe();
            }

            if (m_Chest != null)
            {
                float u = (Time.time - m_BreathStart) / m_BreathLength;
                float rise = u >= 0f && u <= 1f ? Mathf.Sin(Mathf.PI * u) : 0f;
                m_Chest.localScale = new Vector3(m_ChestRest.x, m_ChestRest.y * (1f + m_ChestRise * rise), m_ChestRest.z);
            }
        }

        void Breathe()
        {
            breaths++;
            float interval = 60f / Mathf.Max(4, m_Patient != null ? m_Patient.respiratoryRate : 16);
            // Squeeze the 2.75 s clip into fast breathing so breaths don't overlap.
            float pitch = m_BreathClip != null ? Mathf.Clamp(m_BreathClip.length / (interval * 0.9f), 1f, 1.8f) : 1f;
            m_BreathLength = (m_BreathClip != null ? m_BreathClip.length : 2.75f) / pitch;
            m_BreathStart = Time.time;
            if (m_Audio == null || m_BreathClip == null) return;
            m_Audio.pitch = pitch;
            m_Audio.PlayOneShot(m_BreathClip, m_Volume);
        }
    }
}
