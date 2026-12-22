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
        const float k_Beside = 0.16f;     // put down somewhere, the two ends lie this far apart
        const float k_Apart = 0.6f;       // left lying further apart than this, the bulb comes back to the cuff
        const float k_NoRolling = 30f;
        const float k_FromEdge = 0.07f;   // keep at least this far from the edge of a table
        const float k_Lift = 0.035f;      // half the thickness of the bulb and the cuff

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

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
            if (m_Cuff == null || m_Bulb == null) { enabled = false; return; }
            // The round bulb used to roll across the trolley and off its edge, pulling the tube along.
            m_Bulb.body.angularDamping = m_Cuff.body.angularDamping = k_NoRolling;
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
            else if (!bulbHeld && cuffHeld && (m_Bulb.follows || length > k_FollowFrom)) Follow(m_Bulb, Hanging(m_Cuff));
            else if (!bulbHeld && !cuffHeld && !m_Cuff.follows && (m_Bulb.follows || length > k_Apart)) LieBeside(m_Bulb, m_Cuff);
            else if (!bulbHeld) LetGo(m_Bulb);

            if (bulbHeld && !cuffHeld && !onArm && (m_Cuff.follows || length > k_FollowFrom)) Follow(m_Cuff, Hanging(m_Bulb));
            else if (!cuffHeld && !bulbHeld && !onArm && m_Cuff.follows) LieBeside(m_Cuff, m_Bulb);
            else if (!cuffHeld && !onArm) LetGo(m_Cuff);
            else m_Cuff.follows = false;   // XRI is in charge of it
        }

        // Below the end that is carried; over a table or the bed, on top of it instead of inside it.
        static Vector3 Hanging(End held)
        {
            Vector3 p = held.t.position;
            return Surface(p, k_Hang + k_Lift, out float y) ? Beside(p, y) : p + Vector3.down * k_Hang;
        }

        // Both ends were let go: the loose one comes to lie next to the other, on the same surface, and stays there.
        void LieBeside(End loose, End other)
        {
            Vector3 p = other.t.position;
            Vector3 target = Surface(p, 0.3f, out float y) ? Beside(p, y) : p + Vector3.right * k_Beside;   // still falling: fall together
            bool still = other.body.linearVelocity.sqrMagnitude < 0.01f;
            if (still && loose.follows && (loose.t.position - target).sqrMagnitude < 0.0004f) { LetGo(loose); return; }
            Follow(loose, target);
        }

        // A free spot next to the given point, on the surface at height y.
        static Vector3 Beside(Vector3 point, float y)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 outward = Quaternion.AngleAxis(i * 45f, Vector3.up) * Vector3.left, p = point + outward * k_Beside;   // left first: that is how they start on the trolley
                if (Surface(p + Vector3.up * 0.05f, 0.4f, out float there) && Mathf.Abs(there - y) < 0.03f &&
                    Surface(p + outward * k_FromEdge + Vector3.up * 0.05f, 0.4f, out float beyond) && Mathf.Abs(beyond - y) < 0.03f) return new Vector3(p.x, there + k_Lift, p.z);
            }
            return new Vector3(point.x, y + k_Lift, point.z);
        }

        static bool Surface(Vector3 from, float down, out float y)
        {
            y = float.MinValue;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, s_Hits, down, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (s_Hits[i].point.y > y && StandingSpace.IsSolid(s_Hits[i].collider, null) && s_Hits[i].collider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() == null)
                    y = s_Hits[i].point.y;
            return y > float.MinValue;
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
