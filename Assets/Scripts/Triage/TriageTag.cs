using ERResponder.Comfort;
using ERResponder.Feedback;
using ERResponder.Instruments;
using ERResponder.Patients;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Triage
{
    /// <summary>
    /// A coloured triage tag. It is an Instrument of kind TriageTag, so it snaps only into a
    /// patient's wrist socket. Snapping it on records the colour on that patient's
    /// <see cref="PatientVitals"/> (which raises SessionEvents.triageTagged); taking it off clears it.
    /// A colour that does not fit the patient gets a red outline, a buzz and a message; the tag can be taken off and
    /// another one tried, as often as needed.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Instrument))]
    [AddComponentMenu("ER Responder/Triage Tag")]
    public class TriageTag : MonoBehaviour
    {
        [SerializeField] TriageCategory m_Category = TriageCategory.Green;

        /// <summary>Shown for a wrong colour. Does not say which colour is right.</summary>
        public const string wrongTagMessage =
            "This tag colour does not match the patient's readings.\nTake the tag off: the colour rules show while you hold a tag. Then try another one.";

        XRGrabInteractable m_Grab;
        Instrument m_Instrument;
        PatientVitals m_Patient;

        public TriageCategory category { get => m_Category; set => m_Category = value; }

        /// <summary>The patient this tag is on, or null.</summary>
        public PatientVitals taggedPatient => m_Patient;

        /// <summary>True while this tag is on a patient it does not fit.</summary>
        public bool isWrong => m_Patient != null && m_Patient.expectedTriage != TriageCategory.None && m_Patient.expectedTriage != m_Category;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Instrument = GetComponent<Instrument>();
        }

        void OnEnable()
        {
            if (m_Grab == null) return;
            m_Grab.selectEntered.AddListener(OnSelectEntered);
            m_Grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            if (m_Grab == null) return;
            m_Grab.selectEntered.RemoveListener(OnSelectEntered);
            m_Grab.selectExited.RemoveListener(OnSelectExited);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (!(args.interactorObject is InstrumentSocket socket)) return; // picked up by a hand
            var patient = socket.GetComponentInParent<PatientVitals>();
            if (patient == null) return;
            m_Patient = patient;
            patient.SetTriage(m_Category);
            if (!isWrong) return;
            FeedbackService.WrongStep(gameObject, m_Instrument != null ? m_Instrument.lastHand : null);
            StepHud.Toast(wrongTagMessage, 7f);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (!(args.interactorObject is InstrumentSocket) || m_Patient == null) return;
            if (m_Patient.assignedTriage == m_Category) m_Patient.ClearTriage();
            m_Patient = null;
        }

        void OnDestroy()
        {
            if (m_Patient != null && m_Patient.assignedTriage == m_Category) m_Patient.ClearTriage();
        }
    }
}
