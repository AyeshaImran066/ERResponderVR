using ERResponder.Core;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace ERResponder.Patients
{
    /// <summary>
    /// The patient's vitals, read by every instrument. Put it on the patient root (the parent of
    /// the sockets). It implements the oximeter, BP machine and stethoscope interfaces, so those
    /// instruments read this patient's values from the profile with no extra wiring.
    /// It also tells the BP machine which patient its cuff is on when the cuff snaps to an arm.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Patient Vitals")]
    public class PatientVitals : MonoBehaviour, IOximetrySource, IBloodPressureSource, IAuscultationSource
    {
        [SerializeField] PatientVitalsProfile m_Profile;

        InstrumentSocket[] m_Sockets;

        public PatientVitalsProfile profile { get => m_Profile; set => m_Profile = value; }

        public string patientId => m_Profile != null ? m_Profile.patientId : name;
        public string displayName => m_Profile != null ? m_Profile.displayName : name;
        public PupilState pupilState => m_Profile != null ? m_Profile.pupils : PupilState.Reactive;
        public TriageCategory expectedTriage => m_Profile != null ? m_Profile.expectedTriage : TriageCategory.None;

        /// <summary>The triage tag currently on this patient's wrist, or None.</summary>
        public TriageCategory assignedTriage { get; private set; } = TriageCategory.None;

        public int respiratoryRate => m_Profile != null ? m_Profile.respiratoryRate : 16;
        public bool irregularBreathing => m_Profile != null && m_Profile.irregularBreathing;

        // IOximetrySource (pulse oximeter)
        public int spo2Percent => m_Profile != null ? m_Profile.spo2Percent : 98;
        public int pulseBpm => m_Profile != null ? m_Profile.pulseBpm : 76;

        // IBloodPressureSource (BP machine)
        public int systolicMmHg => m_Profile != null ? m_Profile.systolic : 120;
        public int diastolicMmHg => m_Profile != null ? m_Profile.diastolic : 80;

        // IAuscultationSource (stethoscope)
        public AudioClip heartClip => m_Profile != null ? m_Profile.heartClip : null;
        public AudioClip lungClip => m_Profile != null ? m_Profile.lungClip : null;
        public string heartNote => m_Profile != null ? m_Profile.heartNote : "76 bpm, regular";
        public string lungNote => m_Profile != null ? m_Profile.lungNote : "clear";

        void Awake() => m_Sockets = GetComponentsInChildren<InstrumentSocket>(true);

        void OnEnable()
        {
            if (m_Sockets == null) return;
            foreach (var s in m_Sockets) s.selectEntered.AddListener(OnSocketFilled);
        }

        void OnDisable()
        {
            if (m_Sockets == null) return;
            foreach (var s in m_Sockets) s.selectEntered.RemoveListener(OnSocketFilled);
        }

        void OnSocketFilled(SelectEnterEventArgs args)
        {
            var instrument = args.interactableObject?.transform.GetComponentInParent<Instrument>();
            if (instrument == null || instrument.kind != InstrumentKind.BloodPressureCuff) return;

            var machine = instrument.GetComponentInParent<BPMachine>();
            if (machine == null) machine = FindAnyObjectByType<BPMachine>();
            if (machine != null) machine.SetPatient(this);
        }

        /// <summary>Called by a triage tag when it snaps onto this patient's wrist.</summary>
        public void SetTriage(TriageCategory category)
        {
            if (assignedTriage == category) return;
            assignedTriage = category;
            SessionEvents.RaiseTriageTagged(this, category);
        }

        /// <summary>Called by a triage tag when it is taken off this patient's wrist.</summary>
        public void ClearTriage()
        {
            if (assignedTriage == TriageCategory.None) return;
            var old = assignedTriage;
            assignedTriage = TriageCategory.None;
            SessionEvents.RaiseTriageCleared(this, old);
        }
    }
}
