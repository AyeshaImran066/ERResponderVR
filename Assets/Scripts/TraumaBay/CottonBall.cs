using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// A cotton ball used to clean the wound. It is a physics prop, not an Instrument: it is never
    /// grabbed by hand, only clamped by the forceps (<see cref="ForcepsClamp"/>).
    /// It goes Dry -> Soaked (dipped in pyodine) -> Used (dabbed on the wound), and its material
    /// changes at each step so the user can see which cotton balls are ready.
    /// Week 3: released inside the clinical waste bin (<see cref="ClinicalWasteZone"/>) it is marked
    /// disposed once and deactivated (never destroyed), and the forceps can no longer pick it up.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    [AddComponentMenu("ER Responder/Trauma Bay/Cotton Ball")]
    public class CottonBall : MonoBehaviour
    {
        public enum State { Dry = 0, Soaked = 1, Used = 2 }

        [SerializeField] State m_State = State.Dry;
        [Tooltip("Renderers whose material shows the state. Empty = every renderer under this object.")]
        [SerializeField] Renderer[] m_Renderers;
        [SerializeField] Material m_SoakedMaterial;
        [Tooltip("Optional. Left empty, used cotton keeps the soaked material.")]
        [SerializeField] Material m_UsedMaterial;
        [Tooltip("Child that holds the renderers (no colliders). While clamped, the forceps move the Rigidbody " +
                 "with physics and place only this child exactly at the jaws each frame. Found automatically if empty.")]
        [SerializeField] Transform m_Visual;

        [Header("Events")]
        public UnityEvent onSoaked = new UnityEvent();
        public UnityEvent onUsed = new UnityEvent();
        [Tooltip("Week 3: raised once when the ball is released inside the clinical waste bin.")]
        public UnityEvent onDisposed = new UnityEvent();

        Rigidbody m_Body;
        bool m_Disposed;
        Collider[] m_Colliders;
        Material[][] m_DryMaterials;

        public State state => m_State;
        public bool isDry => m_State == State.Dry;
        public bool isSoaked => m_State == State.Soaked;
        public bool isUsed => m_State == State.Used;

        /// <summary>True once the ball has gone into the clinical waste. Independent of <see cref="state"/>.</summary>
        public bool isDisposed => m_Disposed;

        public Material soakedMaterial { get => m_SoakedMaterial; set => m_SoakedMaterial = value; }
        public Material usedMaterial { get => m_UsedMaterial; set => m_UsedMaterial = value; }
        public Renderer[] renderers { get => m_Renderers; set => m_Renderers = value; }

        /// <summary>The forceps currently holding this cotton ball, or null.</summary>
        public ForcepsClamp clampedBy { get; internal set; }
        public bool isClamped => clampedBy != null;

        public Rigidbody body => m_Body != null ? m_Body : (m_Body = GetComponent<Rigidbody>());

        /// <summary>The cotton ball's solid colliders (cached).</summary>
        public Collider[] colliders
        {
            get
            {
                if (m_Colliders == null) m_Colliders = GetComponentsInChildren<Collider>(true);
                return m_Colliders;
            }
        }

        /// <summary>The render-only child moved by the forceps while clamped, or null (then the whole object follows).</summary>
        public Transform visual { get => m_Visual; set => m_Visual = value; }

        /// <summary>The visual child's pose relative to this object when not clamped.</summary>
        internal Vector3 visualRestPosition { get; private set; }
        internal Quaternion visualRestRotation { get; private set; } = Quaternion.identity;

        /// <summary>The sphere collider used for contact tests, or null.</summary>
        public SphereCollider sphere => GetComponent<SphereCollider>();

        /// <summary>World-space radius of the ball (sphere collider, else renderer bounds).</summary>
        public float radius
        {
            get
            {
                var s = sphere;
                if (s != null)
                {
                    var l = transform.lossyScale;
                    return s.radius * Mathf.Max(Mathf.Abs(l.x), Mathf.Max(Mathf.Abs(l.y), Mathf.Abs(l.z)));
                }
                var r = FirstRenderer();
                return r != null ? r.bounds.extents.magnitude * 0.577f : 0.0125f;
            }
        }

        /// <summary>World-space centre of the ball (its sphere collider if it has one).</summary>
        public Vector3 centre
        {
            get
            {
                var sphere = GetComponent<SphereCollider>();
                if (sphere != null) return transform.TransformPoint(sphere.center);
                var r = FirstRenderer();
                return r != null ? r.bounds.center : transform.position;
            }
        }

        void Awake()
        {
            m_Body = GetComponent<Rigidbody>();
            if (m_Renderers == null || m_Renderers.Length == 0) m_Renderers = GetComponentsInChildren<Renderer>(true);
            m_DryMaterials = new Material[m_Renderers.Length][];
            for (int i = 0; i < m_Renderers.Length; i++)
                m_DryMaterials[i] = m_Renderers[i] != null ? m_Renderers[i].sharedMaterials : null;
            if (m_Visual == null) m_Visual = FindVisualChild();
            if (m_Visual != null)
            {
                visualRestPosition = m_Visual.localPosition;
                visualRestRotation = m_Visual.localRotation;
            }
            ApplyLook();
        }

        /// <summary>Puts the visual child back on the Rigidbody (after the forceps let go).</summary>
        internal void ResetVisual()
        {
            if (m_Visual != null) m_Visual.SetLocalPositionAndRotation(visualRestPosition, visualRestRotation);
        }

        // The direct child that contains every renderer and no collider, e.g. the CottonBallModel instance.
        Transform FindVisualChild()
        {
            var first = FirstRenderer();
            if (first == null || first.transform == transform) return null;
            var t = first.transform;
            while (t.parent != null && t.parent != transform) t = t.parent;
            if (t.parent != transform) return null;
            foreach (var r in m_Renderers)
                if (r != null && !r.transform.IsChildOf(t)) return null;
            if (t.GetComponentInChildren<Collider>(true) != null) return null;
            return t;
        }

        /// <summary>Dry -> Soaked. Returns false (and changes nothing) if it was not dry, so repeated dips are harmless.</summary>
        public bool Soak()
        {
            if (m_State != State.Dry) return false;
            m_State = State.Soaked;
            ApplyLook();
            onSoaked.Invoke();
            return true;
        }

        /// <summary>Soaked -> Used. Returns false if it was not soaked.</summary>
        public bool MarkUsed()
        {
            if (m_State != State.Soaked) return false;
            m_State = State.Used;
            ApplyLook();
            onUsed.Invoke();
            return true;
        }

        /// <summary>
        /// Marks the ball disposed. Returns false (and changes nothing) if it already was, so a ball is only
        /// ever disposed once. Lets go of the forceps first if it is still clamped. Deactivating it is up to the caller.
        /// </summary>
        public bool MarkDisposed()
        {
            if (m_Disposed) return false;
            m_Disposed = true;
            if (clampedBy != null) clampedBy.Release();
            onDisposed.Invoke();
            return true;
        }

        void ApplyLook()
        {
            if (m_Renderers == null) return;
            Material mat = null;
            if (m_State == State.Soaked) mat = m_SoakedMaterial;
            else if (m_State == State.Used) mat = m_UsedMaterial != null ? m_UsedMaterial : m_SoakedMaterial;

            for (int i = 0; i < m_Renderers.Length; i++)
            {
                var r = m_Renderers[i];
                if (r == null) continue;
                if (mat == null)
                {
                    if (m_DryMaterials != null && i < m_DryMaterials.Length && m_DryMaterials[i] != null)
                        r.sharedMaterials = m_DryMaterials[i];
                    continue;
                }
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                r.sharedMaterials = mats;
            }
        }

        Renderer FirstRenderer()
        {
            if (m_Renderers != null)
                foreach (var r in m_Renderers) if (r != null) return r;
            return GetComponentInChildren<Renderer>();
        }

        // ------------------------------------------------------------ gentle settling after a release

        float m_OriginalMaxDepenetration = float.NaN;
        float m_SettleUntil;

        /// <summary>
        /// For <paramref name="seconds"/>, caps how fast physics may push this ball out of anything it still
        /// touches, so a release next to (or slightly inside) solid geometry eases it out instead of shooting it.
        /// The ball's own setting is remembered once and put back afterwards.
        /// </summary>
        internal void BeginSettling(float maxSpeed, float seconds)
        {
            var b = body;
            if (b == null) return;
            if (float.IsNaN(m_OriginalMaxDepenetration)) m_OriginalMaxDepenetration = b.maxDepenetrationVelocity;
            b.maxDepenetrationVelocity = Mathf.Min(m_OriginalMaxDepenetration, Mathf.Max(0.01f, maxSpeed));
            m_SettleUntil = Mathf.Max(m_SettleUntil, Time.time + Mathf.Max(0f, seconds));
        }

        /// <summary>Puts the ball's own depenetration speed back now.</summary>
        internal void EndSettling()
        {
            if (float.IsNaN(m_OriginalMaxDepenetration)) return;
            var b = body;
            if (b != null) b.maxDepenetrationVelocity = m_OriginalMaxDepenetration;
            m_OriginalMaxDepenetration = float.NaN;
        }

        void Update()
        {
            if (!float.IsNaN(m_OriginalMaxDepenetration) && Time.time >= m_SettleUntil) EndSettling();
        }

        void OnDisable()
        {
            // Leaving the scene or being disabled while clamped: let the forceps forget it cleanly.
            if (clampedBy != null) clampedBy.Release();
            EndSettling();
        }
    }
}
