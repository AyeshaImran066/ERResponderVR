using ERResponder.Patients;
using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.Environment
{
    /// <summary>
    /// Bedside monitor. Shows the patient's heart rate, SpO2, blood pressure and breathing rate,
    /// and beeps once per heartbeat as a 3D sound (quiet, so four monitors don't drown each other out).
    /// The heart symbol flashes with each beat.
    /// </summary>
    [AddComponentMenu("ER Responder/Patient Monitor")]
    public class PatientMonitor : MonoBehaviour
    {
        [SerializeField] PatientVitals m_Patient;
        [SerializeField] Text m_HeartRate;
        [SerializeField] Text m_SpO2;
        [SerializeField] Text m_BloodPressure;
        [SerializeField] Text m_Breathing;
        [SerializeField] Graphic m_HeartSymbol;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_BeepClip;
        [SerializeField, Range(0f, 1f)] float m_BeepVolume = 0.35f;
        [Tooltip("Higher pitch when SpO2 is low, like real monitors.")]
        [SerializeField] bool m_PitchFollowsSpO2 = true;

        float m_NextBeat;
        float m_FlashUntil;

        public PatientVitals patient { get => m_Patient; set => m_Patient = value; }
        public Text heartRateText { get => m_HeartRate; set => m_HeartRate = value; }
        public Text spo2Text { get => m_SpO2; set => m_SpO2 = value; }
        public Text bloodPressureText { get => m_BloodPressure; set => m_BloodPressure = value; }
        public Text breathingText { get => m_Breathing; set => m_Breathing = value; }
        public Graphic heartSymbol { get => m_HeartSymbol; set => m_HeartSymbol = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip beepClip { get => m_BeepClip; set => m_BeepClip = value; }

        /// <summary>Number of beeps so far (for tests).</summary>
        public int beats { get; private set; }

        void Start()
        {
            Refresh();
            // Start each monitor at a different point in the cycle so they don't beep in unison.
            m_NextBeat = Time.time + Random.Range(0f, BeatInterval());
        }

        float BeatInterval() => 60f / Mathf.Max(20, m_Patient != null ? m_Patient.pulseBpm : 76);

        void Update()
        {
            if (Time.time >= m_NextBeat)
            {
                m_NextBeat += BeatInterval();
                if (m_NextBeat < Time.time) m_NextBeat = Time.time + BeatInterval();
                Beat();
            }
            if (m_HeartSymbol != null) m_HeartSymbol.enabled = Time.time < m_FlashUntil;
        }

        void Beat()
        {
            beats++;
            m_FlashUntil = Time.time + 0.15f;
            if (m_Audio == null || m_BeepClip == null) return;
            if (m_PitchFollowsSpO2 && m_Patient != null)
                m_Audio.pitch = Mathf.Lerp(0.8f, 1.0f, Mathf.InverseLerp(80f, 100f, m_Patient.spo2Percent));
            m_Audio.PlayOneShot(m_BeepClip, m_BeepVolume);
        }

        public void Refresh()
        {
            if (m_Patient == null) return;
            if (m_HeartRate != null) m_HeartRate.text = m_Patient.pulseBpm.ToString();
            if (m_SpO2 != null) m_SpO2.text = $"{m_Patient.spo2Percent}";
            if (m_BloodPressure != null) m_BloodPressure.text = $"{m_Patient.systolicMmHg}/{m_Patient.diastolicMmHg}";
            if (m_Breathing != null) m_Breathing.text = m_Patient.respiratoryRate.ToString();
        }
    }
}
