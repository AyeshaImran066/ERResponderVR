using System.Collections.Generic;
using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// Lets the forceps pick up a cotton ball. Closing the jaws (<see cref="ForcepsJaws"/>) with the
    /// tip touching a cotton ball clamps it: the ball turns kinematic and stops colliding with the
    /// forceps. Opening the jaws (or letting go of the forceps, which springs them open) drops it again.
    ///
    /// While clamped the ball is moved two ways, so physics and rendering both stay correct:
    ///   - its Rigidbody is driven with MovePosition / MoveRotation in FixedUpdate, so it pushes other
    ///     objects with a real velocity instead of teleporting into them;
    ///   - only its render-only child (<see cref="CottonBall.visual"/>) is placed exactly at the jaws in
    ///     LateUpdate and just before rendering, so it does not trail the forceps between physics steps.
    /// On release the ball is first moved out of any solid geometry it ended up inside (a small, bounded
    /// correction), then given back its own Rigidbody settings with a temporary cap on how fast physics
    /// may push it, so it settles instead of popping out.
    /// The ball is never re-parented, so the hierarchy and the forceps' Instrument and XRGrabInteractable
    /// stay untouched.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ForcepsJaws))]
    [AddComponentMenu("ER Responder/Trauma Bay/Forceps Clamp")]
    public class ForcepsClamp : MonoBehaviour
    {
        [Tooltip("Where the centre of a clamped cotton ball sits. Defaults to the jaws' Tip.")]
        [SerializeField] Transform m_ClampPoint;
        [Tooltip("A cotton ball whose surface is within this distance of the clamp point can be picked up.")]
        [SerializeField, Range(0.002f, 0.05f)] float m_PickupRadius = 0.022f;
        [Tooltip("Jaw closure (0 open .. 1 closed) at which a cotton ball is clamped.")]
        [SerializeField, Range(0.3f, 1f)] float m_ClampAt = 0.6f;
        [Tooltip("Jaw closure below which a clamped cotton ball is released. Kept at least 0.05 below Clamp At, so it does not flicker.")]
        [SerializeField, Range(0f, 0.6f)] float m_ReleaseAt = 0.35f;
        [Tooltip("Arms stop at this angle (degrees) while holding cotton, so they look pressed into it. Kept between the jaws' closed and open angles.")]
        [SerializeField, Range(-1f, 5f)] float m_ClampedArmAngle = 1.5f;
        [SerializeField] LayerMask m_CottonLayers = ~0;

        [Header("Release")]
        [Tooltip("Solid geometry a released ball is moved out of (static or kinematic colliders on these layers).")]
        [SerializeField] LayerMask m_SolidLayers = ~0;
        [Tooltip("Largest distance (metres) a released ball may be moved to get it out of solid geometry. " +
                 "Smaller than the ball's radius plus a wall, so it can only be pushed back out the side it went in.")]
        [SerializeField, Range(0f, 0.05f)] float m_MaxReleaseCorrection = 0.02f;
        [Tooltip("For a short time after release, physics may push the ball out of anything at no more than this speed (m/s).")]
        [SerializeField, Range(0.01f, 2f)] float m_SettleSpeed = 0.3f;
        [SerializeField, Range(0f, 3f)] float m_SettleSeconds = 0.5f;
        [Tooltip("The ball leaves the jaws with the forceps' own velocity, capped at this speed (m/s).")]
        [SerializeField, Range(0f, 10f)] float m_MaxReleaseSpeed = 3f;

        [Header("After release")]
        [Tooltip("A dropped ball collides with the forceps again once it is this far (metres) from them.")]
        [SerializeField, Range(0f, 0.02f)] float m_SeparationMargin = 0.003f;
        [Tooltip("After this many seconds a dropped ball collides with the forceps again even if it still touches them (with the settling cap, so it eases apart).")]
        [SerializeField, Range(0.1f, 10f)] float m_MaxIgnoreSeconds = 3f;

        [Header("Events")]
        public UnityEvent<CottonBall> onClamped = new UnityEvent<CottonBall>();
        public UnityEvent<CottonBall> onReleased = new UnityEvent<CottonBall>();

        /// <summary>
        /// Week 3: raised by every forceps after a ball has been let go and its physics given back (after
        /// <see cref="onReleased"/>), so zones such as the clinical waste bin can react to a release without
        /// a reference to each pair of forceps.
        /// </summary>
        public static event System.Action<ForcepsClamp, CottonBall> cottonReleased;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cottonReleased = null;

        const float k_MinHysteresis = 0.05f;
        static readonly Collider[] s_Hits = new Collider[16];

        ForcepsJaws m_Jaws;
        Instrument m_Instrument;
        Rigidbody m_Body;
        Collider[] m_OwnColliders;

        CottonBall m_Held;
        Vector3 m_HeldLocalPos;      // the ball's pivot, in clamp-point space
        Quaternion m_HeldLocalRot;
        bool m_WasKinematic;
        RigidbodyInterpolation m_WasInterpolation;
        bool m_ArmedForClamp = true;

        struct Separating { public CottonBall cotton; public float since; }

        // Balls just dropped: they keep ignoring the forceps until they are clear of them (or time runs out).
        readonly List<Separating> m_Separating = new List<Separating>();

        public CottonBall held => m_Held;
        public bool isHolding => m_Held != null;
        public Transform clampPoint { get => m_ClampPoint; set => m_ClampPoint = value; }

        /// <summary>The Instrument on these forceps (for haptics to the hand that holds them).</summary>
        public Instrument instrument => m_Instrument;

        void Awake()
        {
            m_Jaws = GetComponent<ForcepsJaws>();
            m_Instrument = GetComponent<Instrument>();
            m_Body = GetComponent<Rigidbody>();
            var solid = new List<Collider>();
            foreach (var c in GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) solid.Add(c);
            m_OwnColliders = solid.ToArray();
        }

        void OnValidate()
        {
            m_PickupRadius = Mathf.Max(0.002f, m_PickupRadius);
            m_ClampAt = Mathf.Clamp(m_ClampAt, 0.3f, 1f);
            m_ReleaseAt = Mathf.Clamp(m_ReleaseAt, 0f, m_ClampAt - k_MinHysteresis);
            var jaws = GetComponent<ForcepsJaws>();
            if (jaws != null)
                m_ClampedArmAngle = Mathf.Clamp(m_ClampedArmAngle, jaws.closedAngle, jaws.openAngle);
            m_MaxReleaseCorrection = Mathf.Max(0f, m_MaxReleaseCorrection);
            m_SettleSpeed = Mathf.Max(0.01f, m_SettleSpeed);
            m_SettleSeconds = Mathf.Max(0f, m_SettleSeconds);
            m_MaxReleaseSpeed = Mathf.Max(0f, m_MaxReleaseSpeed);
            m_SeparationMargin = Mathf.Max(0f, m_SeparationMargin);
            m_MaxIgnoreSeconds = Mathf.Max(0.1f, m_MaxIgnoreSeconds);
        }

        Transform Point => m_ClampPoint != null ? m_ClampPoint : m_Jaws.tip;

        void OnEnable() => Application.onBeforeRender += OnBeforeRender;

        // The closed or opening tips used to push a ball away before it could be grabbed. The tips pass through the
        // cotton instead; it is only ever held by the clamp itself.
        void Start()
        {
            foreach (var c in FindObjectsByType<CottonBall>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) SetIgnore(c, true);
        }

        void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRender;
            Release();
            m_Separating.Clear();
        }

        void Update()
        {
            if (!m_Held && !ReferenceEquals(m_Held, null))   // destroyed while held
            {
                m_Held = null;
                m_Jaws.stopAngle = null;
            }

            float closure = m_Jaws.closure;
            if (m_Held == null)
            {
                if (closure <= m_ReleaseAt) m_ArmedForClamp = true;
                else if (m_ArmedForClamp && closure >= m_ClampAt)
                {
                    m_ArmedForClamp = false;   // one attempt per squeeze
                    TryClamp();
                }
            }
            else if (closure <= m_ReleaseAt)
            {
                Release();
                m_ArmedForClamp = true;
            }

            UpdateSeparating();
        }

        // ------------------------------------------------------------ following

        void TargetPose(out Vector3 pos, out Quaternion rot)
        {
            var p = Point;
            pos = p.TransformPoint(m_HeldLocalPos);
            rot = p.rotation * m_HeldLocalRot;
        }

        // Physics: move the kinematic body to the jaws, with a velocity, once per physics step.
        void FixedUpdate()
        {
            if (m_Held == null) return;
            TargetPose(out var pos, out var rot);
            var body = m_Held.body;
            body.MovePosition(pos);
            body.MoveRotation(rot);
        }

        void LateUpdate() => PlaceVisual();

        // XRI moves held objects again just before rendering; place the visual then too.
        // Whether this runs after XRI's own update is not verified (see HANDOVER_UNITY_WEEK2.md).
        void OnBeforeRender() => PlaceVisual();

        // Rendering: put the visual child exactly at the jaws; the physics body may be up to one step behind.
        void PlaceVisual()
        {
            if (m_Held == null) return;
            TargetPose(out var pos, out var rot);
            var visual = m_Held.visual;
            if (visual == null)
            {
                // No separate visual child: fall back to moving the whole ball (the body is kinematic).
                m_Held.transform.SetPositionAndRotation(pos, rot);
                return;
            }
            var scale = m_Held.transform.lossyScale;
            visual.SetPositionAndRotation(pos + rot * Vector3.Scale(scale, m_Held.visualRestPosition), rot * m_Held.visualRestRotation);
        }

        // ------------------------------------------------------------ clamp

        /// <summary>Clamps the nearest free cotton ball touching the clamp point. Returns true if one was clamped.</summary>
        public bool TryClamp()
        {
            if (m_Held != null) return false;
            var p = Point.position;
            int n = Physics.OverlapSphereNonAlloc(p, m_PickupRadius, s_Hits, m_CottonLayers, QueryTriggerInteraction.Ignore);
            CottonBall best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var body = s_Hits[i].attachedRigidbody;
                var cotton = body != null ? body.GetComponent<CottonBall>() : s_Hits[i].GetComponentInParent<CottonBall>();
                if (cotton == null || cotton.isClamped || cotton.isDisposed || !cotton.isActiveAndEnabled) continue;
                float d = (cotton.centre - p).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = cotton; }
            }
            if (best == null) return false;
            Attach(best);
            return true;
        }

        void Attach(CottonBall cotton)
        {
            m_Held = cotton;
            cotton.clampedBy = this;
            RemoveSeparating(cotton);
            cotton.EndSettling();

            var body = cotton.body;
            m_WasKinematic = body.isKinematic;
            m_WasInterpolation = body.interpolation;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;   // the visual child is placed every frame instead
            SetIgnore(cotton, true);

            // Keep the ball's current orientation; its centre goes onto the clamp point.
            var p = Point;
            Vector3 pivotFromCentre = cotton.transform.position - cotton.centre;
            m_HeldLocalPos = p.InverseTransformPoint(p.position + pivotFromCentre);
            m_HeldLocalRot = Quaternion.Inverse(p.rotation) * cotton.transform.rotation;

            // One small snap (the ball is already touching the tip); from here on it moves with MovePosition.
            TargetPose(out var pos, out var rot);
            cotton.transform.SetPositionAndRotation(pos, rot);
            body.position = pos;
            body.rotation = rot;
            PlaceVisual();

            m_Jaws.stopAngle = m_ClampedArmAngle;
            if (m_Instrument != null) InstrumentFeedback.Pulse(m_Instrument.lastHand, 0.35f, 0.05f);
            onClamped.Invoke(cotton);
        }

        // ------------------------------------------------------------ release

        /// <summary>Drops the clamped cotton ball, if any. Safe to call at any time.</summary>
        public void Release()
        {
            if (m_Jaws != null) m_Jaws.stopAngle = null;
            var cotton = m_Held;
            m_Held = null;
            if (cotton == null) return;   // also true for a destroyed ball
            cotton.clampedBy = null;

            // Bring the body to where the ball is drawn, put the visual back on it, then step out of anything solid.
            var body = cotton.body;
            Vector3 pos = cotton.transform.position;
            Quaternion rot = cotton.transform.rotation;
            if (m_Jaws != null) TargetPose(out pos, out rot);
            cotton.ResetVisual();
            Vector3 correction = ResolveOverlap(cotton, pos, rot);
            pos += correction;
            cotton.transform.SetPositionAndRotation(pos, rot);
            body.position = pos;
            body.rotation = rot;

            body.isKinematic = m_WasKinematic;
            body.interpolation = m_WasInterpolation;
            if (!body.isKinematic)
            {
                cotton.BeginSettling(m_SettleSpeed, m_SettleSeconds);
                // Leave with the forceps' motion so it does not hang in the air; none if it had to be moved out of something.
                Vector3 v = Vector3.zero;
                if (correction == Vector3.zero && m_Body != null && !m_Body.isKinematic)
                    v = Vector3.ClampMagnitude(m_Body.GetPointVelocity(pos), m_MaxReleaseSpeed);
                body.linearVelocity = v;
                body.angularVelocity = Vector3.zero;
                body.WakeUp();
            }
            AddSeparating(cotton);
            onReleased.Invoke(cotton);
            cottonReleased?.Invoke(this, cotton);
        }

        /// <summary>
        /// How far to move the ball (with its pivot at <paramref name="pos"/>) so it no longer overlaps static or
        /// kinematic solid geometry. Each pass moves it out of the deepest overlap along that collider's own
        /// exit direction; the total is capped, so it can never be carried through a wall.
        /// Dynamic objects are left to physics (the settling cap keeps that gentle). The forceps are ignored.
        /// </summary>
        Vector3 ResolveOverlap(CottonBall cotton, Vector3 pos, Quaternion rot)
        {
            var sphere = cotton.sphere;
            if (sphere == null || !IsLive(sphere) || m_MaxReleaseCorrection <= 0f) return Vector3.zero;   // e.g. scene unloading

            Vector3 total = Vector3.zero;
            float r = cotton.radius;
            Vector3 localCentre = Vector3.Scale(cotton.transform.lossyScale, sphere.center);
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 p = pos + total;
                Vector3 centre = p + rot * localCentre;
                int n = Physics.OverlapSphereNonAlloc(centre, r, s_Hits, m_SolidLayers, QueryTriggerInteraction.Ignore);
                Vector3 bestDir = Vector3.zero;
                float bestDist = 0f;
                for (int i = 0; i < n; i++)
                {
                    var other = s_Hits[i];
                    if (!IsLive(other) || other == sphere || IsOwn(other) || IsPartOf(cotton, other)) continue;
                    var ob = other.attachedRigidbody;
                    if (ob != null && !ob.isKinematic) continue;
                    if (Physics.ComputePenetration(sphere, p, rot, other, other.transform.position, other.transform.rotation,
                            out var dir, out var dist) && dist > bestDist)
                    {
                        bestDist = dist;
                        bestDir = dir;
                    }
                }
                if (bestDist <= 0f) break;
                total += bestDir * (bestDist + 0.0005f);
                if (total.magnitude >= m_MaxReleaseCorrection)
                {
                    total = Vector3.ClampMagnitude(total, m_MaxReleaseCorrection);
                    break;
                }
            }
            return total;
        }

        // ------------------------------------------------------------ separating from the forceps

        void AddSeparating(CottonBall cotton)
        {
            RemoveSeparating(cotton);
            m_Separating.Add(new Separating { cotton = cotton, since = Time.time });
        }

        void RemoveSeparating(CottonBall cotton)
        {
            for (int i = m_Separating.Count - 1; i >= 0; i--)
                if (m_Separating[i].cotton == cotton) m_Separating.RemoveAt(i);
        }

        void UpdateSeparating()
        {
            for (int i = m_Separating.Count - 1; i >= 0; i--)
            {
                var s = m_Separating[i];
                var c = s.cotton;
                if (c == null) { m_Separating.RemoveAt(i); continue; }
                if (c.isClamped) continue;
                bool clear = !TouchesForceps(c);
                bool timedOut = Time.time - s.since >= m_MaxIgnoreSeconds;
                if (!clear && !timedOut) continue;
                if (!clear) c.BeginSettling(m_SettleSpeed, m_SettleSeconds);   // still touching: ease apart
                m_Separating.RemoveAt(i);
            }
        }

        /// <summary>True if the ball's sphere is within the margin of any forceps collider (exact closest-point test).</summary>
        bool TouchesForceps(CottonBall cotton)
        {
            var sphere = cotton.sphere;
            if (sphere != null && sphere.enabled)
            {
                Vector3 centre = cotton.centre;
                float reach = cotton.radius + m_SeparationMargin;
                foreach (var b in m_OwnColliders)
                {
                    if (!IsLive(b)) continue;
                    if ((b.ClosestPoint(centre) - centre).sqrMagnitude <= reach * reach) return true;
                }
                return false;
            }
            // No sphere: fall back to bounds (conservative; the time limit still applies).
            foreach (var a in cotton.colliders)
            {
                if (!IsLive(a)) continue;
                var ab = a.bounds;
                ab.Expand(m_SeparationMargin * 2f);
                foreach (var b in m_OwnColliders)
                    if (IsLive(b) && ab.Intersects(b.bounds)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ helpers

        bool IsOwn(Collider c)
        {
            foreach (var own in m_OwnColliders) if (own == c) return true;
            return false;
        }

        static bool IsPartOf(CottonBall cotton, Collider c)
        {
            foreach (var own in cotton.colliders) if (own == c) return true;
            return false;
        }

        void SetIgnore(CottonBall cotton, bool ignore)
        {
            if (cotton == null) return;
            foreach (var a in cotton.colliders)
            {
                if (!IsLive(a)) continue;
                foreach (var b in m_OwnColliders)
                    if (IsLive(b)) Physics.IgnoreCollision(a, b, ignore);
            }
        }

        // Physics.IgnoreCollision logs an error for inactive colliders (e.g. while a scene unloads).
        static bool IsLive(Collider c) => c != null && !c.isTrigger && c.enabled && c.gameObject.activeInHierarchy;
    }
}
