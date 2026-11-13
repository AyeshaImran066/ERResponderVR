using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Marks a grabbable object as a clinical instrument of a particular kind.
    /// Put this on the same object as the XRGrabInteractable.
    /// </summary>
    [DisallowMultipleComponent]
    public class Instrument : MonoBehaviour
    {
        [SerializeField] InstrumentKind m_Kind = InstrumentKind.None;
        [SerializeField] string m_DisplayName = string.Empty;

        XRGrabInteractable m_Grab;

        /// <summary>What this instrument is. Sockets match on this.</summary>
        public InstrumentKind kind { get => m_Kind; set => m_Kind = value; }

        /// <summary>Name shown in prompts and the bedside UI box.</summary>
        public string displayName => string.IsNullOrEmpty(m_DisplayName) ? m_Kind.ToString() : m_DisplayName;

        public XRGrabInteractable grabInteractable
        {
            get
            {
                if (m_Grab == null) m_Grab = GetComponent<XRGrabInteractable>();
                return m_Grab;
            }
        }

        /// <summary>True while a hand is holding this instrument.</summary>
        public bool isHeld =>
            grabInteractable != null && grabInteractable.isSelected &&
            grabInteractable.interactorsSelecting.Any(i => !(i is XRSocketInteractor));

        /// <summary>True once this instrument has snapped into a socket on the patient.</summary>
        public bool isInSocket =>
            grabInteractable != null && grabInteractable.isSelected &&
            grabInteractable.interactorsSelecting.Any(i => i is XRSocketInteractor);

        /// <summary>The hand that held this instrument most recently, so feedback can reach it after release.</summary>
        public XRBaseInputInteractor lastHand { get; private set; }

        void Awake() => m_Grab = GetComponent<XRGrabInteractable>();

        void OnEnable()
        {
            if (grabInteractable != null) grabInteractable.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            if (m_Grab != null) m_Grab.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRBaseInputInteractor hand) lastHand = hand;
        }
    }
}
