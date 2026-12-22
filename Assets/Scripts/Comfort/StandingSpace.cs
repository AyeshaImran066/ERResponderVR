using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Comfort
{
    /// <summary>Answers "can a person stand here?" and finds the nearest place where they can.</summary>
    public static class StandingSpace
    {
        public const float BodyRadius = 0.2f;
        const float k_Low = 0.4f, k_High = 1.5f;      // capsule above the floor: ignores the floor itself
        const float k_Step = 0.1f;

        static readonly Collider[] s_Hits = new Collider[32];

        /// <summary>True when the body would overlap a wall, bed, patient or furniture at this floor point.</summary>
        public static bool IsBlocked(Vector3 floor, Transform rig)
        {
            int n = Physics.OverlapCapsuleNonAlloc(floor + Vector3.up * (k_Low + BodyRadius), floor + Vector3.up * (k_High - BodyRadius),
                BodyRadius, s_Hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (IsSolid(s_Hits[i], rig)) return true;
            return false;
        }

        /// <summary>True when there is a floor under this point (from about head height down).</summary>
        public static bool HasFloor(Vector3 point, Transform rig, float down = 4f)
        {
            var hits = Physics.RaycastAll(point, Vector3.down, down, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits) if (IsSolid(h.collider, rig)) return true;
            return false;
        }

        /// <summary>The free floor point nearest to <paramref name="wanted"/>, never on the other side of a wall or curtain.</summary>
        public static bool TryFindNearest(Vector3 wanted, Transform rig, float maxDistance, out Vector3 found)
        {
            found = wanted;
            if (!IsBlocked(wanted, rig)) return true;
            for (float r = k_Step; r <= maxDistance; r += k_Step)
            {
                float best = float.MaxValue;
                int around = Mathf.Max(12, Mathf.CeilToInt(2f * Mathf.PI * r / k_Step));
                var head = Camera.main != null ? Camera.main.transform.position : wanted;
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    Vector3 p = wanted + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (!HasFloor(p + Vector3.up * 0.3f, rig, 0.5f) || IsBlocked(p, rig) || WallBetween(wanted, p, rig)) continue;
                    float d = (new Vector3(head.x, p.y, head.z) - p).sqrMagnitude;   // of equally near places, the one closest to the user
                    if (d < best) { best = d; found = p; }
                }
                if (best < float.MaxValue) return true;
            }
            return false;
        }

        static bool WallBetween(Vector3 a, Vector3 b, Transform rig)
        {
            Vector3 up = Vector3.up * 1.25f, dir = b - a;   // above beds and trolleys, below the top of the curtains
            foreach (var h in Physics.RaycastAll(a + up, dir.normalized, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (IsSolid(h.collider, rig)) return true;
            return false;
        }

        /// <summary>True for walls, furniture, curtains and patients; false for the user and for things that can be picked up.</summary>
        public static bool IsSolid(Collider c, Transform rig)
        {
            if (c == null || (rig != null && c.transform.IsChildOf(rig))) return false;
            var rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return false;                       // loose items
            return c.GetComponentInParent<XRBaseInteractable>() == null || c.GetComponentInParent<WholeFloorTeleport>() != null;
        }
    }
}
