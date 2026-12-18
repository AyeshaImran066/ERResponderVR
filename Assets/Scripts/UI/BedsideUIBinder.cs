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

        public BedsideUIBox box { get => m_Box; set => m_Box = value; }
        public Transform patientRoot { get => m_PatientRoot; set => m_PatientRoot = value; }
        public BPMachine bpMachine { get => m_BPMachine; set => m_BPMachine = value; }
        public string patientName { get => m_PatientName; set => m_PatientName = value; }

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
                m_BPMachine.onWrongStep.AddListener(OnWarning);
            }

            m_Box.SetTitle(m_PatientName);
            RefreshPrompt();
        }

        void OnSocketFilled(InstrumentSocket socket, SelectEnterEventArgs args)
        {
            var provider = args.interactableObject?.transform.GetComponentInParent<IBedsideReadingProvider>();
            string label = null, value = null;

            if (provider != null)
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
            if (socket.accepts == InstrumentKind.BloodPressureCuff) m_Box.ClearReading(k_CuffLabel);
            RefreshPrompt();
        }

        void OnPressureChanged(float mmHg)
        {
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
            m_HasBPReading = true;
            m_Box.ClearReading(k_CuffLabel);
            m_Box.SetReading(k_BPLabel, $"{systolic} / {diastolic} mmHg");
            RefreshPrompt();
        }

        void OnWarning(string message) => m_Box.ShowWarning(message);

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
            else if (arm != null && !m_HasBPReading)
            {
                if (!arm.isFilled)
                    m_Box.SetPrompt("Wrap the BP cuff around the upper arm.");
                else if (m_BPMachine != null && m_BPMachine.phase == BPMachine.Phase.Deflating)
                    m_Box.SetPrompt("Watch the needle fall and wait for the reading.");
                else
                    m_Box.SetPrompt("Hold the bulb and squeeze it with the trigger until the needle passes 150.");
            }
            else if (chest != null && !chest.isFilled && !m_SocketLabels.ContainsKey(chest))
                m_Box.SetPrompt("Place the stethoscope on the chest and listen.");
            else
                m_Box.SetPrompt("Readings complete. Take a tag from the rack and put it on the LEFT WRIST. Raise your left hand to see the colour guide.");
        }
    }
}
