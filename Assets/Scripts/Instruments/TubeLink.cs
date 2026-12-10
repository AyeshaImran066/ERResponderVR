using UnityEngine;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Draws the rubber tubing between two moving parts (cuff, gauge, bulb) with a LineRenderer,
    /// so the tubes still join up after the cuff is snapped onto the arm and the bulb is picked up.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class TubeLink : MonoBehaviour
    {
        [SerializeField] Transform m_From;
        [SerializeField] Transform m_To;
        [Tooltip("How far the tube sags between the two ends, in metres.")]
        [SerializeField, Range(0f, 0.3f)] float m_Sag = 0.05f;
        [Tooltip("Caps the sag to this fraction of the distance between the ends, so a short tube does not droop through a table.")]
        [SerializeField, Range(0.05f, 2f)] float m_SagPerMetre = 2f;
        [SerializeField, Range(2, 24)] int m_Segments = 12;

        LineRenderer m_Line;
        Vector3[] m_Points;

        public Transform from { get => m_From; set => m_From = value; }
        public Transform to { get => m_To; set => m_To = value; }
        public float sag { get => m_Sag; set => m_Sag = Mathf.Clamp(value, 0f, 0.3f); }
        public float sagPerMetre { get => m_SagPerMetre; set => m_SagPerMetre = Mathf.Clamp(value, 0.05f, 2f); }

        void Awake() => Rebuild();

        void OnValidate() => Rebuild();

        void Rebuild()
        {
            m_Line = GetComponent<LineRenderer>();
            if (m_Line == null) return;
            m_Segments = Mathf.Clamp(m_Segments, 2, 24);
            m_Line.positionCount = m_Segments;
            m_Line.useWorldSpace = true;
            if (m_Points == null || m_Points.Length != m_Segments) m_Points = new Vector3[m_Segments];
        }

        void LateUpdate()
        {
            if (m_Line == null || m_From == null || m_To == null) return;
            if (m_Points == null || m_Points.Length != m_Line.positionCount) Rebuild();

            Vector3 a = m_From.position;
            Vector3 b = m_To.position;
            float sagNow = Mathf.Min(m_Sag, Vector3.Distance(a, b) * m_SagPerMetre);
            for (int i = 0; i < m_Points.Length; i++)
            {
                float t = i / (float)(m_Points.Length - 1);
                // Straight line plus a parabolic sag, so the tube hangs instead of cutting across.
                m_Points[i] = Vector3.Lerp(a, b, t) + Vector3.down * (sagNow * 4f * t * (1f - t));
            }
            m_Line.SetPositions(m_Points);
        }
    }
}
