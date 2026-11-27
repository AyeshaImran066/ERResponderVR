using System.Collections.Generic;
using UnityEngine;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// Finds the cotton balls inside a zone collider (box or sphere, usually a trigger) by asking the
    /// physics engine directly, once per physics step. Unlike OnTriggerEnter/Exit this gives no
    /// duplicate or missed events when a cotton ball is clamped (made kinematic) inside the zone,
    /// and it keeps working when a held ball stops moving and its body goes to sleep.
    /// </summary>
    static class TraumaBayZone
    {
        static readonly Collider[] s_Hits = new Collider[32];

        /// <summary>Fills <paramref name="results"/> with the distinct cotton balls overlapping <paramref name="zone"/>.</summary>
        public static void FindCotton(Collider zone, LayerMask layers, List<CottonBall> results)
        {
            results.Clear();
            if (zone == null || !zone.enabled || !zone.gameObject.activeInHierarchy) return;

            int n;
            var t = zone.transform;
            if (zone is BoxCollider box)
            {
                Vector3 half = Vector3.Scale(box.size, Abs(t.lossyScale)) * 0.5f;
                n = Physics.OverlapBoxNonAlloc(t.TransformPoint(box.center), half, s_Hits, t.rotation, layers, QueryTriggerInteraction.Ignore);
            }
            else if (zone is SphereCollider sphere)
            {
                var s = Abs(t.lossyScale);
                float r = sphere.radius * Mathf.Max(s.x, Mathf.Max(s.y, s.z));
                n = Physics.OverlapSphereNonAlloc(t.TransformPoint(sphere.center), r, s_Hits, layers, QueryTriggerInteraction.Ignore);
            }
            else
            {
                var b = zone.bounds;
                n = Physics.OverlapBoxNonAlloc(b.center, b.extents, s_Hits, Quaternion.identity, layers, QueryTriggerInteraction.Ignore);
            }

            for (int i = 0; i < n; i++)
            {
                var body = s_Hits[i].attachedRigidbody;
                var cotton = body != null ? body.GetComponent<CottonBall>() : null;
                if (cotton != null && cotton.isActiveAndEnabled && !results.Contains(cotton)) results.Add(cotton);
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }

    /// <summary>Time a single cotton ball has spent in a zone; restarts if a different ball arrives or it leaves.</summary>
    struct DwellTimer
    {
        CottonBall m_Current;
        float m_Seconds;

        public CottonBall current => m_Current;

        /// <summary>Adds <paramref name="dt"/> for <paramref name="cotton"/> (null = nothing in the zone) and returns its total time.</summary>
        public float Tick(CottonBall cotton, float dt)
        {
            if (cotton != m_Current) { m_Current = cotton; m_Seconds = 0f; }
            if (cotton == null) return 0f;
            m_Seconds += dt;
            return m_Seconds;
        }

        public void Reset() { m_Current = null; m_Seconds = 0f; }
    }
}
