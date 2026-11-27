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
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Instrument))]
    [AddComponentMenu("ER Responder/Triage Tag")]
    public class TriageTag : MonoBehaviour
    {
        [SerializeField] TriageCategory m_Category = TriageCategory.Green;

        XRGrabInteractable m_Grab;
        PatientVitals m_Patient;

        public TriageCategory category { get => m_Category; set => m_Category = value; }

        /// <summary>The patient this tag is on, or null.</summary>
        public PatientVitals taggedPatient => m_Patient;

        void Awake() => m_Grab = GetComponent<XRGrabInteractable>();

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
