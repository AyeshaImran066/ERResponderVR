using ERResponder.Instruments;
using ERResponder.Triage;
using ERResponder.TraumaBay;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Comfort
{
    /// <summary>
    /// A dropped item stays where it fell, so the user can pick it up. If nobody does, it goes back to the place it
    /// started from after a while (small things are hard to find on the floor), and a message says so. An item that has
    /// left the hospital (fell through or beyond the floor) goes back at once.
    /// Also stops fast-moving items passing through the floor.
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemRespawner : MonoBehaviour
    {
        const float k_BelowFloor = -0.3f;
        const float k_CheckEvery = 0.5f;
        const float k_NoFloorSeconds = 1.5f;
        const float k_OnFloorHeight = 0.3f;    // lower than this and well below home: it is lying on the floor
        const float k_OnFloorSeconds = 10f;

        XRGrabInteractable m_Grab;
        Rigidbody m_Body;
        BandageDressing m_Bandage;
        Vector3 m_HomePosition;
        Quaternion m_HomeRotation;
        float m_NextCheck, m_NoFloorSince = -1f, m_OnFloorSince = -1f;

        public static void AddToAll()
        {
            var tutorial = FindAnyObjectByType<TutorialStation>();
            foreach (var grab in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (grab.GetComponent<ItemRespawner>() != null) continue;
                bool item = grab.GetComponent<Instrument>() != null || grab.GetComponent<BPBulb>() != null ||
                            grab.GetComponentInChildren<ForcepsClamp>() != null || grab.GetComponent<BandageDressing>() != null ||
                            (tutorial != null && tutorial.practiceObject == grab);
                if (item) grab.gameObject.AddComponent<ItemRespawner>();
            }
        }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Body = GetComponent<Rigidbody>();
            m_Bandage = GetComponent<BandageDressing>();
            m_HomePosition = transform.position;
            m_HomeRotation = transform.rotation;
            if (m_Body != null) m_Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        void Update()
        {
            if (Time.time < m_NextCheck) return;
            m_NextCheck = Time.time + k_CheckEvery;
            if (m_Grab == null || m_Grab.isSelected || (m_Bandage != null && m_Bandage.isApplied)) { m_NoFloorSince = m_OnFloorSince = -1f; return; }

            bool lost = transform.position.y < k_BelowFloor;
            if (!lost)
            {
                if (StandingSpace.HasFloor(transform.position + Vector3.up * 0.1f, transform))
                {
                    m_NoFloorSince = -1f;
                    CheckOnFloor();
                    return;
                }
                if (m_NoFloorSince < 0f) m_NoFloorSince = Time.time;
                lost = Time.time - m_NoFloorSince >= k_NoFloorSeconds;
            }
            if (lost) ReturnHome();
        }

        void CheckOnFloor()
        {
            bool onFloor = transform.position.y < k_OnFloorHeight && m_HomePosition.y > k_OnFloorHeight + 0.2f &&
                           !m_Grab.isHovered && (m_Body == null || !m_Body.isKinematic);   // not while a hand reaches for it, or a tube carries it
            if (!onFloor) { m_OnFloorSince = -1f; return; }
            if (m_OnFloorSince < 0f) m_OnFloorSince = Time.time;
            if (Time.time - m_OnFloorSince < k_OnFloorSeconds) return;
            if (GetComponent<TriageTag>() == null && StartMenu.hasStarted)
                StepHud.Note("PUT BACK", $"The {ItemName()} was on the floor. It is back in its place.", 5f);
            ReturnHome();
        }

        string ItemName()
        {
            if (GetComponent<BPBulb>() != null) return "BP bulb";
            if (m_Bandage != null) return "bandage";
            if (GetComponentInChildren<ForcepsClamp>() != null) return "forceps";
            var instrument = GetComponent<Instrument>();
            if (instrument == null) return "practice block";
            switch (instrument.kind)
            {
                case InstrumentKind.BloodPressureCuff: return "BP cuff";
                case InstrumentKind.PulseOximeter: return "pulse oximeter";
                default: return instrument.displayName.ToLowerInvariant();
            }
        }

        void ReturnHome()
        {
            m_NoFloorSince = m_OnFloorSince = -1f;
            if (GetComponent<TriageTag>() != null) { Destroy(gameObject); return; }   // the rack has already made a new one
            if (m_Body != null)
            {
                if (!m_Body.isKinematic) { m_Body.linearVelocity = Vector3.zero; m_Body.angularVelocity = Vector3.zero; }
                m_Body.position = m_HomePosition;
                m_Body.rotation = m_HomeRotation;
            }
            transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
        }
    }
}
