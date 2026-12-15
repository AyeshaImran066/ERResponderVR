using ERResponder.Instruments;
using ERResponder.Triage;
using ERResponder.TraumaBay;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Comfort
{
    /// <summary>
    /// Puts an instrument back where it started when it has been dropped on the floor (or has fallen
    /// well below where it rested) and nobody is holding it, so a dropped tool never has to be found.
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemRespawner : MonoBehaviour
    {
        const float k_DropHeight = 0.4f;   // metres below its resting height
        const float k_Delay = 1.0f;        // seconds on the floor before it returns
        const float k_FarDistance = 3.5f;  // metres from the head: out of reach
        const float k_FarDelay = 6f;       // seconds out of reach before it returns
        float m_FarSince = -1f;
        BandageDressing m_Bandage;

        XRGrabInteractable m_Grab;
        Rigidbody m_Body;
        Vector3 m_HomePosition;
        Quaternion m_HomeRotation;
        float m_LostSince = -1f;

        public static void AddToAll()
        {
            foreach (var grab in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (grab.GetComponent<ItemRespawner>() != null) continue;
                bool item = grab.GetComponent<Instrument>() != null || grab.GetComponent<TriageTag>() != null ||
                            grab.GetComponentInChildren<ForcepsClamp>() != null || grab.GetComponent<BandageDressing>() != null;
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
        }

        void Update()
        {
            if (m_Grab == null) return;
            if (m_Grab.isSelected || (m_Bandage != null && m_Bandage.isApplied)) { m_LostSince = -1f; m_FarSince = -1f; return; }

            // Out of reach (fell into or behind something, or was thrown): come back after a few seconds.
            var cam = Camera.main;
            bool far = cam != null && (transform.position - cam.transform.position).sqrMagnitude > k_FarDistance * k_FarDistance
                       && (transform.position - m_HomePosition).sqrMagnitude > 1f;
            if (!far) m_FarSince = -1f;
            else if (m_FarSince < 0f) m_FarSince = Time.time;
            bool farLong = far && Time.time - m_FarSince >= k_FarDelay;

            bool lost = transform.position.y < m_HomePosition.y - k_DropHeight;
            if (!lost && !farLong) { m_LostSince = -1f; return; }
            if (!farLong)
            {
                if (m_LostSince < 0f) { m_LostSince = Time.time; return; }
                if (Time.time - m_LostSince < k_Delay) return;
            }
            m_FarSince = -1f;

            if (m_Body != null)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
                m_Body.position = m_HomePosition;
                m_Body.rotation = m_HomeRotation;
            }
            transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
            m_LostSince = -1f;
        }
    }
}
