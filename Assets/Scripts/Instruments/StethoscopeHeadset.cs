using UnityEngine;

namespace ERResponder.Instruments
{
    /// <summary>
    /// The ear tubes and earpieces of the stethoscope. While the chest piece is held or on a
    /// patient, they hang around the user's neck (as when listening); otherwise they lie next
    /// to the chest piece. The rubber tube between them is drawn by a TubeLink.
    /// Lives as a child of the chest piece in the prefab and detaches at start, so it does not
    /// move rigidly with the chest piece.
    /// </summary>
    [AddComponentMenu("ER Responder/Stethoscope Headset")]
    public class StethoscopeHeadset : MonoBehaviour
    {
        [SerializeField] Instrument m_ChestPiece;
        [Tooltip("Where the yoke hangs relative to the head: right, up, forward (metres).")]
        [SerializeField] Vector3 m_NeckOffset = new Vector3(0f, -0.33f, 0.07f);
        [Tooltip("Where the ear tubes lie relative to the chest piece when it is put down (world metres).")]
        [SerializeField] Vector3 m_RestOffset = new Vector3(-0.04f, 0.003f, -0.01f);
        [SerializeField, Range(1f, 30f)] float m_Follow = 12f;

        const float k_PutOn = 1.0f;   // metres from the head to the chest piece
        public const float TakeOffDistance = 1.2f;

        Transform m_Head;
        bool m_Snap = true;

        public Instrument chestPiece { get => m_ChestPiece; set => m_ChestPiece = value; }

        /// <summary>True while the ear tubes hang around the user's neck.</summary>
        public bool isWorn { get; private set; }

        void Start()
        {
            if (m_ChestPiece == null) m_ChestPiece = GetComponentInParent<Instrument>();
            if (m_ChestPiece != null && transform.parent != null && transform.IsChildOf(m_ChestPiece.transform))
                transform.SetParent(m_ChestPiece.transform.parent, true);
        }

        void LateUpdate()
        {
            if (m_ChestPiece == null) return;
            if (m_Head == null && Camera.main != null) m_Head = Camera.main.transform;

            // Taken off when the user steps away from the patient, so the tube never stretches across the room.
            float reach = m_Head != null ? Vector3.Distance(m_Head.position, m_ChestPiece.transform.position) : float.MaxValue;
            isWorn = m_Head != null && (m_ChestPiece.isHeld || (m_ChestPiece.isInSocket && reach < (isWorn ? TakeOffDistance : k_PutOn)));
            Vector3 pos; Quaternion rot;
            if (isWorn)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                var yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                pos = m_Head.position + yaw * m_NeckOffset;
                rot = yaw;
            }
            else
            {
                pos = m_ChestPiece.transform.position + m_RestOffset;
                rot = Quaternion.Euler(90f, -90f, 0f);   // lying flat, earpieces toward -X
            }
            if (m_Snap) { transform.SetPositionAndRotation(pos, rot); m_Snap = false; return; }
            float k = 1f - Mathf.Exp(-m_Follow * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, pos, k), Quaternion.Slerp(transform.rotation, rot, k));
        }
    }
}
