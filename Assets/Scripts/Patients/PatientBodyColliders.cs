using System.Collections.Generic;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Patients
{
    /// <summary>
    /// Sits next to the patient's solid colliders (the "Colliders" child of PatientAvatar, built by
    /// AyeshaBuilder.BuildBodyColliders), so dropped items rest on the patient instead of falling through.
    ///
    /// An instrument belongs partly inside the body when it is in its socket (the cuff goes round the arm). XRI gives
    /// it its physics back the moment the hand lets go, before the socket takes it, so a solid body would push it away.
    /// Therefore an instrument ignores this body while a socket on the patient hovers or holds it. Sockets lying on the
    /// patient without being part of the prefab (the Trauma Bay wound) are included.
    ///
    /// No events: before every physics step the sockets are asked what they hover and hold, and each pair's real state
    /// (Physics.GetIgnoreCollision) is corrected to match. A missed event, or an instrument or patient switched off and on
    /// again, therefore cannot leave a pair ignored. An instrument is only forgotten once its pairs are seen to be solid.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Patient Body Colliders")]
    public class PatientBodyColliders : MonoBehaviour
    {
        const float k_SocketMargin = 0.15f;   // metres around the body in which a socket counts as "on this patient"

        Collider[] m_Body;
        readonly List<InstrumentSocket> m_Sockets = new List<InstrumentSocket>();
        readonly HashSet<Collider> m_Wanted = new HashSet<Collider>();     // should pass through the body now
        readonly HashSet<Collider> m_Tracked = new HashSet<Collider>();    // may be ignored: wanted, or not yet seen solid
        readonly List<Collider> m_Done = new List<Collider>();

        void Awake() => m_Body = GetComponents<Collider>();

        void Start()
        {
            if (m_Body.Length == 0) return;
            var bounds = m_Body[0].bounds;
            foreach (var c in m_Body) bounds.Encapsulate(c.bounds);
            bounds.Expand(2f * k_SocketMargin);
            foreach (var s in FindObjectsByType<InstrumentSocket>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s.gameObject.scene == gameObject.scene && bounds.Contains(s.transform.position)) m_Sockets.Add(s);
        }

        void FixedUpdate()
        {
            m_Wanted.Clear();
            foreach (var s in m_Sockets)
            {
                if (s == null || !s.isActiveAndEnabled) continue;
                foreach (var item in s.interactablesHovered) Want(item);
                foreach (var item in s.interactablesSelected) Want(item);
            }
            Apply();
        }

        // Switched off: nothing may stay ignored because nobody is watching any more. Whatever cannot be changed now
        // (inactive) stays tracked and is corrected in the first physics step after this is switched on again.
        void OnDisable()
        {
            m_Wanted.Clear();
            Apply();
        }

        void Want(IXRInteractable item)
        {
            if (item == null || item is Object o && o == null) return;   // destroyed
            foreach (var c in item.colliders)
                if (c != null) { m_Wanted.Add(c); m_Tracked.Add(c); }
        }

        void Apply()
        {
            m_Done.Clear();
            foreach (var c in m_Tracked)
                if (c == null || Match(c, m_Wanted.Contains(c))) m_Done.Add(c);
            foreach (var c in m_Done) m_Tracked.Remove(c);
        }

        /// <summary>Sets every pair of this collider with the body. True when it is verified solid and can be forgotten.</summary>
        bool Match(Collider c, bool ignore)
        {
            if (!Usable(c)) return false;   // try again once it is active
            bool all = true;
            foreach (var b in m_Body)
            {
                if (b == null) continue;
                if (!Usable(b)) { all = false; continue; }
                if (Physics.GetIgnoreCollision(c, b) != ignore) Physics.IgnoreCollision(c, b, ignore);
            }
            return all && !ignore;
        }

        // Ignore pairs can only be set on active, enabled colliders.
        static bool Usable(Collider c) => c.enabled && c.gameObject.activeInHierarchy;
    }
}
