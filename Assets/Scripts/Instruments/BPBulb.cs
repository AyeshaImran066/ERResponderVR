using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Instruments
{
    /// <summary>
    /// The rubber bulb. Pulling the trigger while holding it squeezes it once,
    /// which is one pump of the cuff.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [AddComponentMenu("ER Responder/BP Bulb")]
    public class BPBulb : MonoBehaviour
    {
        [SerializeField] BPMachine m_Machine;

        XRGrabInteractable m_Grab;

        public BPMachine machine { get => m_Machine; set => m_Machine = value; }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            if (m_Machine == null) m_Machine = GetComponentInParent<BPMachine>();
        }

        void OnEnable()
        {
            if (m_Grab != null) m_Grab.activated.AddListener(OnActivated);
        }

        void OnDisable()
        {
            if (m_Grab != null) m_Grab.activated.RemoveListener(OnActivated);
        }

        void OnActivated(ActivateEventArgs args)
        {
            if (m_Machine != null) m_Machine.Pump();
        }
    }
}
