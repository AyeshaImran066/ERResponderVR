using UnityEngine;

namespace ERResponder.Patients
{
    /// <summary>
    /// Everything the instruments can measure on one patient. One asset per patient in
    /// Assets/Data/Patients; a <see cref="PatientVitals"/> on the patient avatar points at it.
    /// Create more with Assets > Create > ER Responder > Patient Vitals Profile.
    /// </summary>
    [CreateAssetMenu(menuName = "ER Responder/Patient Vitals Profile", fileName = "Patient_X")]
    public class PatientVitalsProfile : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Short unique id used in logs and SessionData, e.g. P1.")]
        public string patientId = "P1";
        public string displayName = "Patient 1";
        [TextArea(2, 4)] public string presentation = "Conscious, talking, minor cuts.";

        [Header("Pulse oximeter")]
        [Range(50, 100)] public int spo2Percent = 98;
        [Range(20, 220)] public int pulseBpm = 76;

        [Header("Blood pressure (mmHg)")]
        [Range(40, 260)] public int systolic = 120;
        [Range(20, 160)] public int diastolic = 80;

        [Header("Breathing (breaths per minute)")]
        [Range(4, 50)] public int respiratoryRate = 16;
        [Tooltip("Uneven breathing, e.g. after a head injury.")]
        public bool irregularBreathing;

        [Header("Penlight")]
        public PupilState pupils = PupilState.Reactive;

        [Header("Stethoscope")]
        public AudioClip heartClip;
        public AudioClip lungClip;
        public string heartNote = "76 bpm, regular";
        public string lungNote = "clear";

        [Header("Triage")]
        [Tooltip("The correct tag for this patient, used to score triage accuracy.")]
        public TriageCategory expectedTriage = TriageCategory.Green;
    }
}
