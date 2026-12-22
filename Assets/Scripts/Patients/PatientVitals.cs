using ERResponder.Core;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace ERResponder.Patients
{
    /// <summary>Values that stay hidden on the bedside monitor until the user has measured them.</summary>
    [System.Flags]
    public enum VitalSign { None = 0, Pulse = 1, SpO2 = 2, BloodPressure = 4 }

    /// <summary>
    /// The patient's vitals, read by every instrument. Put it on the patient root (the parent of
    /// the sockets). It implements the oximeter, BP machine and stethoscope interfaces, so those
    /// instruments read this patient's values from the profile with no extra wiring.
    /// It also tells the BP machine which patient its cuff is on when the cuff snaps to an arm, and
    /// remembers which values have been measured on this patient (see <see cref="HasMeasured"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Patient Vitals")]
    public class PatientVitals : MonoBehaviour, IOximetrySource, IBloodPressureSource, IAuscultationSource
    {
        [SerializeField] PatientVitalsProfile m_Profile;

        InstrumentSocket[] m_Sockets;
        PulseOximeter m_Oximeter;   // clipped to this patient right now
        BPMachine m_BPMachine;      // its cuff is on this patient right now

        public PatientVitalsProfile profile { get => m_Profile; set => m_Profile = value; }

        public string patientId => m_Profile != null ? m_Profile.patientId : name;
        public string displayName => m_Profile != null ? m_Profile.displayName : name;
        public PupilState pupilState => m_Profile != null ? m_Profile.pupils : PupilState.Reactive;
        public TriageCategory expectedTriage => m_Profile != null ? m_Profile.expectedTriage : TriageCategory.None;

        /// <summary>The triage tag currently on this patient's wrist, or None.</summary>
        public TriageCategory assignedTriage { get; private set; } = TriageCategory.None;

        /// <summary>Everything measured on this patient so far.</summary>
        public VitalSign measured { get; private set; }

        /// <summary>Raised when a value is measured on this patient for the first time.</summary>
        public event System.Action onMeasured;

        public bool HasMeasured(VitalSign sign) => (measured & sign) == sign;

        public void MarkMeasured(VitalSign sign)
        {
            if (HasMeasured(sign)) return;
            measured |= sign;
            onMeasured?.Invoke();
        }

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
            foreach (var s in m_Sockets)
            {
                s.selectEntered.AddListener(OnSocketFilled);
                s.selectExited.AddListener(OnSocketEmptied);
            }
        }

        void OnDisable()
        {
            if (m_Sockets == null) return;
            foreach (var s in m_Sockets)
            {
                s.selectEntered.RemoveListener(OnSocketFilled);
                s.selectExited.RemoveListener(OnSocketEmptied);
            }
            WatchOximeter(null);
            WatchBPMachine(null);
        }

        void OnSocketFilled(SelectEnterEventArgs args)
        {
            var instrument = args.interactableObject?.transform.GetComponentInParent<Instrument>();
            if (instrument == null) return;

            switch (instrument.kind)
            {
                case InstrumentKind.PulseOximeter:
                    WatchOximeter(instrument.GetComponent<PulseOximeter>());   // its numbers appear after a moment
                    break;
                case InstrumentKind.Stethoscope:
                    MarkMeasured(VitalSign.Pulse);                             // the heartbeat can be heard at once
                    break;
                case InstrumentKind.BloodPressureCuff:
                    var machine = instrument.GetComponentInParent<BPMachine>();
                    if (machine == null) machine = FindAnyObjectByType<BPMachine>();
                    if (machine != null) machine.SetPatient(this);
                    WatchBPMachine(machine);
                    break;
            }
        }

        void OnSocketEmptied(SelectExitEventArgs args)
        {
            var instrument = args.interactableObject?.transform.GetComponentInParent<Instrument>();
            if (instrument == null) return;
            if (instrument.kind == InstrumentKind.PulseOximeter) WatchOximeter(null);
            if (instrument.kind == InstrumentKind.BloodPressureCuff) WatchBPMachine(null);
        }

        void WatchOximeter(PulseOximeter oximeter)
        {
            if (m_Oximeter != null) m_Oximeter.onReadingShown.RemoveListener(OnOximeterReading);
            m_Oximeter = oximeter;
            if (m_Oximeter != null) m_Oximeter.onReadingShown.AddListener(OnOximeterReading);
        }

        void WatchBPMachine(BPMachine machine)
        {
            if (m_BPMachine != null) m_BPMachine.onReadingComplete.RemoveListener(OnBPReading);
            m_BPMachine = machine;
            if (m_BPMachine != null) m_BPMachine.onReadingComplete.AddListener(OnBPReading);
        }

        void OnOximeterReading(int spo2, int pulse) => MarkMeasured(VitalSign.SpO2 | VitalSign.Pulse);
        void OnBPReading(int systolic, int diastolic) => MarkMeasured(VitalSign.BloodPressure);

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
