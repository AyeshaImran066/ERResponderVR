using ERResponder.Patients;
using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.Environment
{
    /// <summary>
    /// Bedside monitor. Shows the patient's heart rate, SpO2, blood pressure and breathing rate,
    /// and beeps once per heartbeat as a 3D sound (quiet, so four monitors don't drown each other out).
    /// The heart symbol flashes with each beat.
    /// So that it doesn't give the triage answer away, each value reads "--" until the user has measured it
    /// on this patient (and it stays silent until the pulse is known). Breathing can be seen, so it always shows.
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

        [Tooltip("Show -- until the value has been measured on this patient. Off in the Trauma Bay, where there are no instruments.")]
        [SerializeField] bool m_HideUntilMeasured = true;

        const string k_Hidden = "--";

        PatientVitals m_Listening;
        float m_NextBeat;
        float m_FlashUntil;

        public PatientVitals patient { get => m_Patient; set => m_Patient = value; }
        public bool hideUntilMeasured { get => m_HideUntilMeasured; set => m_HideUntilMeasured = value; }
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
            m_Listening = m_Patient;
            if (m_Listening != null) m_Listening.onMeasured += Refresh;
            Refresh();
            // Start each monitor at a different point in the cycle so they don't beep in unison.
            m_NextBeat = Time.time + Random.Range(0f, BeatInterval());
        }

        void OnDestroy()
        {
            if (m_Listening != null) m_Listening.onMeasured -= Refresh;
        }

        /// <summary>True when the monitor may show this value.</summary>
        public bool Shows(VitalSign sign) => !m_HideUntilMeasured || (m_Patient != null && m_Patient.HasMeasured(sign));

        float BeatInterval() => 60f / Mathf.Max(20, m_Patient != null ? m_Patient.pulseBpm : 76);

        void Update()
        {
            if (Time.time >= m_NextBeat)
            {
                m_NextBeat += BeatInterval();
                if (m_NextBeat < Time.time) m_NextBeat = Time.time + BeatInterval();
                if (Shows(VitalSign.Pulse)) Beat();
            }
            if (m_HeartSymbol != null) m_HeartSymbol.enabled = Time.time < m_FlashUntil;
        }

        void Beat()
        {
            beats++;
            m_FlashUntil = Time.time + 0.15f;
            if (m_Audio == null || m_BeepClip == null) return;
            if (m_PitchFollowsSpO2 && m_Patient != null)   // a low beep would give a low SpO2 away as well
                m_Audio.pitch = Shows(VitalSign.SpO2) ? Mathf.Lerp(0.8f, 1.0f, Mathf.InverseLerp(80f, 100f, m_Patient.spo2Percent)) : 1f;
            m_Audio.PlayOneShot(m_BeepClip, m_BeepVolume);
        }

        public void Refresh()
        {
            if (m_Patient == null) return;
            if (m_HeartRate != null) m_HeartRate.text = Shows(VitalSign.Pulse) ? m_Patient.pulseBpm.ToString() : k_Hidden;
            if (m_SpO2 != null) m_SpO2.text = Shows(VitalSign.SpO2) ? $"{m_Patient.spo2Percent}" : k_Hidden;
            if (m_BloodPressure != null) m_BloodPressure.text = Shows(VitalSign.BloodPressure) ? $"{m_Patient.systolicMmHg}/{m_Patient.diastolicMmHg}" : k_Hidden;
            if (m_Breathing != null) m_Breathing.text = m_Patient.respiratoryRate.ToString();
        }
    }
}
