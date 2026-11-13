using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Haptics and the wrong-step sound for the BP machine, sent to the hand holding the bulb:
    /// a light pulse on every pump, a longer one when the reading is ready, a double buzz on a wrong step.
    /// </summary>
    [RequireComponent(typeof(BPMachine))]
    [AddComponentMenu("ER Responder/BP Machine Feedback")]
    public class BPMachineFeedback : MonoBehaviour
    {
        [SerializeField] XRGrabInteractable m_Bulb;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_WrongClip;

        BPMachine m_Machine;

        public XRGrabInteractable bulb { get => m_Bulb; set => m_Bulb = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip wrongClip { get => m_WrongClip; set => m_WrongClip = value; }

        XRBaseInputInteractor bulbHand =>
            m_Bulb != null && m_Bulb.isSelected
                ? m_Bulb.interactorsSelecting.OfType<XRBaseInputInteractor>().FirstOrDefault()
                : null;

        void Awake() => m_Machine = GetComponent<BPMachine>();

        void OnEnable()
        {
            m_Machine.onPumped.AddListener(OnPumped);
            m_Machine.onReadingComplete.AddListener(OnReadingComplete);
            m_Machine.onWrongStep.AddListener(OnWrongStep);
        }

        void OnDisable()
        {
            m_Machine.onPumped.RemoveListener(OnPumped);
            m_Machine.onReadingComplete.RemoveListener(OnReadingComplete);
            m_Machine.onWrongStep.RemoveListener(OnWrongStep);
        }

        void OnPumped() => InstrumentFeedback.Pulse(bulbHand, 0.45f, 0.06f);

        void OnReadingComplete(int systolic, int diastolic) => InstrumentFeedback.Pulse(bulbHand, 0.8f, 0.2f);

        void OnWrongStep(string message)
        {
            if (m_Audio != null && m_WrongClip != null) m_Audio.PlayOneShot(m_WrongClip);
            InstrumentFeedback.DoubleBuzz(this, bulbHand);
        }
    }
}
