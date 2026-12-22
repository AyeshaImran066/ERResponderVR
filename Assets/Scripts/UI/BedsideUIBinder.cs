using System.Collections.Generic;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace ERResponder.UI
{
    /// <summary>
    /// Connects one patient's sockets and the BP machine to that patient's bedside box, so the
    /// box updates as the user acts: it prompts the next step, shows each reading when its
    /// instrument snaps on, tracks the cuff pressure while pumping, and shows warnings.
    /// </summary>
    [AddComponentMenu("ER Responder/Bedside UI Binder")]
    public class BedsideUIBinder : MonoBehaviour
    {
        const string k_BPLabel = "Blood pressure";
        const string k_CuffLabel = "Cuff pressure";

        [SerializeField] BedsideUIBox m_Box;
        [Tooltip("Root of the patient; its child sockets are the ones shown in this box.")]
        [SerializeField] Transform m_PatientRoot;
        [Tooltip("Leave empty to use the BP machine found in the scene.")]
        [SerializeField] BPMachine m_BPMachine;
        [SerializeField] string m_PatientName = "Patient 1";

        [Header("Shown until the real instruments supply their own values")]
        [SerializeField] int m_FallbackSpO2 = 98;
        [SerializeField] int m_FallbackPulse = 76;

        readonly List<InstrumentSocket> m_Sockets = new List<InstrumentSocket>();
        readonly Dictionary<InstrumentSocket, string> m_SocketLabels = new Dictionary<InstrumentSocket, string>();
        bool m_HasBPReading;
        PulseOximeter m_Oximeter;   // on this patient's finger right now

        static readonly List<BedsideUIBinder> s_All = new List<BedsideUIBinder>();

        public BedsideUIBox box { get => m_Box; set => m_Box = value; }
        public Transform patientRoot { get => m_PatientRoot; set => m_PatientRoot = value; }
        public BPMachine bpMachine { get => m_BPMachine; set => m_BPMachine = value; }
        public string patientName { get => m_PatientName; set => m_PatientName = value; }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        void Start()
        {
            if (m_Box == null) { enabled = false; return; }
            if (m_BPMachine == null) m_BPMachine = FindAnyObjectByType<BPMachine>();

            if (m_PatientRoot != null) m_Sockets.AddRange(m_PatientRoot.GetComponentsInChildren<InstrumentSocket>(true));
            foreach (var socket in m_Sockets)
            {
                var s = socket; // captured per socket
                s.selectEntered.AddListener(args => OnSocketFilled(s, args));
                s.selectExited.AddListener(args => OnSocketEmptied(s));
                var indicator = s.GetComponent<SocketIndicator>();
                if (indicator != null) indicator.onWrongInstrument.AddListener(OnWarning);
            }

            if (m_BPMachine != null)
            {
                m_BPMachine.onPressureChanged.AddListener(OnPressureChanged);
                m_BPMachine.onReadingComplete.AddListener(OnBPReading);
                m_BPMachine.onWrongStep.AddListener(OnBPWarning);
            }

            m_Box.SetTitle(m_PatientName);
            RefreshPrompt();
        }

        void OnSocketFilled(InstrumentSocket socket, SelectEnterEventArgs args)
        {
            var provider = args.interactableObject?.transform.GetComponentInParent<IBedsideReadingProvider>();
            string label = null, value = null;

            if (provider is PulseOximeter oximeter)
            {
                WatchOximeter(oximeter);   // it needs a moment to measure, so there is nothing to show yet
            }
            else if (provider != null)
            {
                label = provider.readingLabel;
                value = provider.readingValue;
            }
            else if (socket.accepts == InstrumentKind.PulseOximeter)
            {
                label = "SpO2 / pulse";
                value = $"{m_FallbackSpO2} %  /  {m_FallbackPulse} bpm";
            }
            else if (socket.accepts == InstrumentKind.Stethoscope)
            {
                label = "Heart and lungs";
                value = "listening";
            }

            if (!string.IsNullOrEmpty(label))
            {
                m_SocketLabels[socket] = label;
                m_Box.SetReading(label, value);
            }
            RefreshPrompt();
        }

        void OnSocketEmptied(InstrumentSocket socket)
        {
            if (socket.accepts == InstrumentKind.PulseOximeter) WatchOximeter(null);
            if (socket.accepts == InstrumentKind.BloodPressureCuff) m_Box.ClearReading(k_CuffLabel);
            RefreshPrompt();
        }

        void WatchOximeter(PulseOximeter oximeter)
        {
            if (m_Oximeter != null) m_Oximeter.onReadingShown.RemoveListener(OnOximeterReading);
            m_Oximeter = oximeter;
            if (m_Oximeter != null) m_Oximeter.onReadingShown.AddListener(OnOximeterReading);
        }

        void OnOximeterReading(int spo2, int pulse)
        {
            var finger = Find(InstrumentKind.PulseOximeter);
            if (finger != null) m_SocketLabels[finger] = m_Oximeter.readingLabel;
            m_Box.SetReading(m_Oximeter.readingLabel, m_Oximeter.readingValue);
            RefreshPrompt();
        }

        /// <summary>True while the cuff is on this patient's arm. There is one BP machine for all patients.</summary>
        bool hasCuff
        {
            get
            {
                var arm = Find(InstrumentKind.BloodPressureCuff);
                return arm != null && m_BPMachine != null && arm.occupant != null && arm.occupant == m_BPMachine.cuff;
            }
        }

        void OnPressureChanged(float mmHg)
        {
            if (!hasCuff) return;
            if (m_BPMachine.phase == BPMachine.Phase.Idle) m_Box.ClearReading(k_CuffLabel);
            if (m_BPMachine.phase == BPMachine.Phase.Inflating || m_BPMachine.phase == BPMachine.Phase.Deflating)
                m_Box.SetReading(k_CuffLabel, Mathf.RoundToInt(mmHg) + " mmHg");
            if (m_BPMachine.phase == BPMachine.Phase.Inflating && m_HasBPReading)
            {
                m_HasBPReading = false; // a new measurement has started
                m_Box.ClearReading(k_BPLabel);
            }
            RefreshPrompt();
        }

        void OnBPReading(int systolic, int diastolic)
        {
            if (!hasCuff) return;
            m_HasBPReading = true;
            m_Box.ClearReading(k_CuffLabel);
            m_Box.SetReading(k_BPLabel, $"{systolic} / {diastolic} mmHg");
            RefreshPrompt();
        }

        void OnWarning(string message) => m_Box.ShowWarning(message);

        // Shown at the patient with the cuff, or at the nearest one when the cuff is on nobody.
        void OnBPWarning(string message)
        {
            if (hasCuff || (!m_BPMachine.cuffOnArm && IsNearestToUser())) OnWarning(message);
        }

        bool IsNearestToUser()
        {
            var cam = Camera.main;
            if (cam == null) return true;
            float mine = (transform.position - cam.transform.position).sqrMagnitude;
            foreach (var other in s_All)
            {
                if (other == this) continue;
                float theirs = (other.transform.position - cam.transform.position).sqrMagnitude;
                bool tie = Mathf.Abs(theirs - mine) < 1e-3f;   // standing exactly between two beds: only one of them speaks
                if (tie ? s_All.IndexOf(other) < s_All.IndexOf(this) : theirs < mine) return false;
            }
            return true;
        }

        InstrumentSocket Find(InstrumentKind kind)
        {
            foreach (var s in m_Sockets) if (s.accepts == kind) return s;
            return null;
        }

        void RefreshPrompt()
        {
            var finger = Find(InstrumentKind.PulseOximeter);
            var arm = Find(InstrumentKind.BloodPressureCuff);
            var chest = Find(InstrumentKind.Stethoscope);

            if (finger != null && !finger.isFilled && !m_SocketLabels.ContainsKey(finger))
                m_Box.SetPrompt("Clip the pulse oximeter onto the fingertip.");
            else if (finger != null && finger.isFilled && !m_SocketLabels.ContainsKey(finger))
                m_Box.SetPrompt("Leave the oximeter on the finger until the numbers appear.");
            else if (arm != null && !m_HasBPReading)
            {
                if (!arm.isFilled)
                    m_Box.SetPrompt("Wrap the BP cuff around the upper arm.");
                else if (m_BPMachine != null && m_BPMachine.phase == BPMachine.Phase.Deflating)
                    m_Box.SetPrompt("Watch the needle fall and wait for the reading.");
                else
                    m_Box.SetPrompt($"Hold the bulb and squeeze the TRIGGER until the pressure passes {BPMachine.PumpTarget}.");
            }
            else if (chest != null && !chest.isFilled && !m_SocketLabels.ContainsKey(chest))
                m_Box.SetPrompt("Place the stethoscope on the chest and listen.");
            else
                m_Box.SetPrompt("All readings taken. Put a colour tag on the LEFT WRIST. Press B or Y for the colours.");
        }
    }
}
