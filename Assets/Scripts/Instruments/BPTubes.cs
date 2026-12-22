using ERResponder.Comfort;
using ERResponder.Patients;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Keeps the cuff and the bulb together, as a real rubber tube does. Carry one and the other hangs from it;
    /// put the cuff on an arm and the bulb lies on the bed beside it, ready to be picked up. Pull the bulb too far
    /// from the cuff and it slips out of the hand. Added by <see cref="BPMachine"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class BPTubes : MonoBehaviour
    {
        const float k_Hang = 0.30f;       // how far the loose end hangs below the held one
        const float k_FollowFrom = 0.45f; // the loose end starts to follow when the tube is this long
        const float k_MaxLength = 1.1f;   // the bulb slips out of the hand beyond this
        const float k_BesideArm = 0.15f;

        BPMachine m_Machine;
        End m_Cuff, m_Bulb;

        class End
        {
            public XRGrabInteractable grab;
            public Rigidbody body;
            public bool follows;
            public int freeFrames;
            public Transform t => grab.transform;
            public bool inHand
            {
                get { foreach (var i in grab.interactorsSelecting) if (!(i is XRSocketInteractor)) return true; return false; }
            }
        }

        void Start()
        {
            m_Machine = GetComponent<BPMachine>();
            var bulb = GetComponentInChildren<BPBulb>(true);
            if (m_Machine == null || m_Machine.cuff == null || bulb == null) { enabled = false; return; }
            m_Cuff = Make(m_Machine.cuff.gameObject);
            m_Bulb = Make(bulb.gameObject);
            if (m_Cuff == null || m_Bulb == null) enabled = false;
        }

        static End Make(GameObject go)
        {
            var grab = go.GetComponent<XRGrabInteractable>();
            var body = go.GetComponent<Rigidbody>();
            return grab != null && body != null ? new End { grab = grab, body = body } : null;
        }

        void LateUpdate()
        {
            bool onArm = m_Machine.cuffOnArm, cuffHeld = m_Cuff.inHand, bulbHeld = m_Bulb.inHand;
            float length = Vector3.Distance(m_Cuff.t.position, m_Bulb.t.position);

            if (bulbHeld && onArm && length > k_MaxLength)
            {
                var manager = m_Bulb.grab.interactionManager;
                if (manager != null) manager.CancelInteractableSelection((IXRSelectInteractable)m_Bulb.grab);
                StepHud.Toast("The tube is not that long. Stay beside the patient while you pump.", 4f);
                bulbHeld = false;
            }

            if (!bulbHeld && onArm) Follow(m_Bulb, BesideArm());
            else if (!bulbHeld && cuffHeld && (m_Bulb.follows || length > k_FollowFrom)) Follow(m_Bulb, m_Cuff.t.position + Vector3.down * k_Hang);
            else if (!bulbHeld) LetGo(m_Bulb);

            if (bulbHeld && !cuffHeld && !onArm && (m_Cuff.follows || length > k_FollowFrom)) Follow(m_Cuff, m_Bulb.t.position + Vector3.down * k_Hang);
            else if (!cuffHeld && !onArm) LetGo(m_Cuff);
            else m_Cuff.follows = false;   // XRI is in charge of it
        }

        Vector3 BesideArm()
        {
            Vector3 cuff = m_Cuff.t.position;
            var patient = Patient();
            Vector3 outward = patient != null ? Vector3.ProjectOnPlane(cuff - patient.position, patient.forward) : Vector3.right;
            outward = Vector3.ProjectOnPlane(outward, Vector3.up);
            outward = outward.sqrMagnitude < 1e-4f ? Vector3.right : outward.normalized;
            return cuff + outward * k_BesideArm + Vector3.down * 0.03f;
        }

        Transform Patient()
        {
            foreach (var i in m_Cuff.grab.interactorsSelecting)
                if (i is InstrumentSocket s) { var p = s.GetComponentInParent<PatientVitals>(); return p != null ? p.transform : null; }
            return null;
        }

        static void Follow(End e, Vector3 target)
        {
            e.follows = true;
            e.freeFrames = 0;
            e.body.isKinematic = true;
            Vector3 p = Vector3.Lerp(e.t.position, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
            Quaternion r = Quaternion.Slerp(e.t.rotation, Quaternion.identity, 1f - Mathf.Exp(-6f * Time.deltaTime));
            e.t.SetPositionAndRotation(p, r);
            e.body.position = p;
            e.body.rotation = r;
        }

        // Give the loose end back to physics, once XRI has finished its own drop.
        static void LetGo(End e)
        {
            if (!e.follows || ++e.freeFrames < 3) return;
            e.follows = false;
            e.body.isKinematic = false;
            e.body.useGravity = true;
            e.body.linearVelocity = Vector3.zero;
            e.body.angularVelocity = Vector3.zero;
        }
    }
}
