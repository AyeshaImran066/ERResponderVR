using UnityEngine;

namespace ERResponder.Triage
{
    /// <summary>
    /// A tray with one slot per triage colour. Whenever a tag is taken from a slot, a fresh one
    /// appears there shortly after, so there are always enough tags for every patient.
    /// </summary>
    [AddComponentMenu("ER Responder/Triage Tag Rack")]
    public class TriageTagRack : MonoBehaviour
    {
        [System.Serializable]
        public class Slot
        {
            public TriageTag prefab;
            public Transform anchor;
            [System.NonSerialized] public TriageTag current;
            [System.NonSerialized] public float emptySince = -1f;
        }

        [SerializeField] Slot[] m_Slots = new Slot[0];
        [Tooltip("A tag this far from its slot counts as taken.")]
        [SerializeField, Range(0.03f, 0.5f)] float m_TakenDistance = 0.1f;
        [SerializeField, Range(0f, 3f)] float m_RefillDelay = 0.6f;

        public Slot[] slots { get => m_Slots; set => m_Slots = value; }

        void Start()
        {
            foreach (var s in m_Slots) Spawn(s);
        }

        void Update()
        {
            foreach (var s in m_Slots)
            {
                if (s.prefab == null || s.anchor == null) continue;
                bool taken = s.current == null ||
                             (s.current.transform.position - s.anchor.position).sqrMagnitude > m_TakenDistance * m_TakenDistance;
                if (!taken) { s.emptySince = -1f; continue; }
                if (s.emptySince < 0f) s.emptySince = Time.time;
                if (Time.time - s.emptySince >= m_RefillDelay) Spawn(s);
            }
        }

        void Spawn(Slot s)
        {
            if (s.prefab == null || s.anchor == null) return;
            s.current = Instantiate(s.prefab, s.anchor.position, s.anchor.rotation);
            s.current.name = s.prefab.name;
            s.emptySince = -1f;
        }
    }
}
