using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace ERResponder.Feedback
{
    /// <summary>
    /// Put next to an InstrumentSocket. A matching instrument in the snap zone gets a green outline;
    /// a non-matching one gets a red outline for a moment. Musab's SocketIndicator still does the
    /// marker colour, click and buzz, so this one only adds the outlines.
    /// </summary>
    [RequireComponent(typeof(InstrumentSocket))]
    [AddComponentMenu("ER Responder/Snap Outline Feedback")]
    public class SnapOutlineFeedback : MonoBehaviour
    {
        [SerializeField, Range(0.5f, 5f)] float m_WrongCooldown = 1.5f;

        InstrumentSocket m_Socket;
        float m_NextWrong;

        void Awake() => m_Socket = GetComponent<InstrumentSocket>();

        void OnEnable()
        {
            m_Socket.hoverEntered.AddListener(OnHoverEntered);
            m_Socket.hoverExited.AddListener(OnHoverExited);
            m_Socket.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            m_Socket.hoverEntered.RemoveListener(OnHoverEntered);
            m_Socket.hoverExited.RemoveListener(OnHoverExited);
            m_Socket.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (m_Socket.isFilled) return;
            FeedbackService.ShowValid(Target(args.interactableObject?.transform), true);
        }

        void OnHoverExited(HoverExitEventArgs args) =>
            FeedbackService.ShowValid(Target(args.interactableObject?.transform), false);

        void OnSelectEntered(SelectEnterEventArgs args) =>
            FeedbackService.ShowValid(Target(args.interactableObject?.transform), false);

        void OnTriggerEnter(Collider other)
        {
            if (m_Socket.isFilled || m_Socket.accepts == InstrumentKind.None || Time.time < m_NextWrong) return;
            var instrument = other.GetComponentInParent<Instrument>();
            if (instrument == null || instrument.kind == m_Socket.accepts) return;
            m_NextWrong = Time.time + m_WrongCooldown;
            // Sound and haptics come from SocketIndicator; only the red outline here.
            FeedbackService.WrongStep(instrument.gameObject, null, playSound: false, haptics: false);
        }

        static GameObject Target(Transform t)
        {
            if (t == null) return null;
            var instrument = t.GetComponentInParent<Instrument>();
            return instrument != null ? instrument.gameObject : t.gameObject;
        }
    }
}
