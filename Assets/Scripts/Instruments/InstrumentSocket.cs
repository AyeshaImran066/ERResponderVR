using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Instruments
{
    /// <summary>
    /// A snap point on the patient (fingertip, upper arm, chest, wrist...).
    /// It only accepts one kind of instrument, and only once the user lets go of it,
    /// so an instrument brought close to the right spot snaps on and the wrong one does not.
    /// </summary>
    [AddComponentMenu("ER Responder/Instrument Socket")]
    public class InstrumentSocket : XRSocketInteractor
    {
        [Header("ER Responder")]
        [Tooltip("Only this kind of instrument may snap in. None accepts anything.")]
        [SerializeField] InstrumentKind m_Accepts = InstrumentKind.None;

        [Tooltip("Where on the patient this socket sits. Used for prompts, not for matching.")]
        [SerializeField] BodySite m_Site = BodySite.None;

        [Tooltip("Wait until the user releases the grip before snapping, so sockets never pull an instrument out of the hand.")]
        [SerializeField] bool m_RequireReleaseBeforeSnap = true;

        public InstrumentKind accepts { get => m_Accepts; set => m_Accepts = value; }
        public BodySite site { get => m_Site; set => m_Site = value; }
        public bool requireReleaseBeforeSnap { get => m_RequireReleaseBeforeSnap; set => m_RequireReleaseBeforeSnap = value; }

        /// <summary>True once an instrument is seated here.</summary>
        public bool isFilled => hasSelection;

        /// <summary>The instrument currently seated here, or null.</summary>
        public Instrument occupant =>
            hasSelection ? interactablesSelected[0].transform.GetComponentInParent<Instrument>() : null;

        // Hovering is allowed for a matching instrument even while it is held, so the
        // user still sees the preview and the highlight before letting go.
        public override bool CanHover(IXRHoverInteractable interactable)
            => base.CanHover(interactable) && KindMatches(interactable);

        public override bool CanSelect(IXRSelectInteractable interactable)
            => base.CanSelect(interactable) && KindMatches(interactable) && !BlockedByHand(interactable);

        bool KindMatches(IXRInteractable interactable)
        {
            if (m_Accepts == InstrumentKind.None) return true;
            if (interactable?.transform == null) return false;
            var instrument = interactable.transform.GetComponentInParent<Instrument>();
            return instrument != null && instrument.kind == m_Accepts;
        }

        bool BlockedByHand(IXRSelectInteractable interactable)
        {
            if (!m_RequireReleaseBeforeSnap || interactable == null) return false;
            return interactable.isSelected &&
                   interactable.interactorsSelecting.Any(i => !(i is XRSocketInteractor));
        }
    }
}
