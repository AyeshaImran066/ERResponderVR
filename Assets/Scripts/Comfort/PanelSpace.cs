using ERResponder.UI;
using UnityEngine;

namespace ERResponder.Comfort
{
    /// <summary>
    /// Puts a floating panel in front of the user without it sinking into a wall, bed, curtain or patient. When something
    /// is in the way the panel comes closer and shrinks by the same amount, so it looks just as big; when there is no
    /// room straight ahead it goes a little to the side.
    /// </summary>
    public static class PanelSpace
    {
        const float k_Margin = 0.06f;
        const float k_Comfortable = 0.33f;   // closer than this part of the normal distance: look for room at the side
        static readonly float[] k_Sides = { 0f, 35f, -35f, 60f, -60f };
        static readonly RaycastHit[] s_Hits = new RaycastHit[32];

        /// <summary>Places a menu upright in front of the head. <paramref name="fullScale"/> is its scale at the normal distance.</summary>
        public static void Place(RectTransform panel, Transform head, Vector3 fullScale, float distance, float drop)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.ProjectOnPlane(head.up, Vector3.up);
            ahead.Normalize();
            var size = new Vector2(panel.rect.width * fullScale.x, panel.rect.height * fullScale.y);

            Vector3 best = ahead;
            float room = 0f;
            foreach (float side in k_Sides)
            {
                Vector3 dir = Quaternion.AngleAxis(side, Vector3.up) * ahead;
                float r = Room(head, dir, size, distance, drop, true);
                if (r > room) { room = r; best = dir; }
                if (room >= k_Comfortable) break;
            }
            room = Mathf.Clamp(room, 0.3f, 1f);
            panel.localScale = fullScale * room;
            panel.SetPositionAndRotation(head.position + (best * distance + Vector3.down * drop) * room, Quaternion.LookRotation(best, Vector3.up));
        }

        /// <summary>How far towards the normal distance a panel can go before it touches something: 1 = all the way.</summary>
        public static float Room(Transform head, Vector3 dir, Vector2 size, float distance, float drop, bool panelsToo)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir), centre = dir * distance + Vector3.down * drop;
            var boxes = panelsToo ? Object.FindObjectsByType<BedsideUIBox>(FindObjectsSortMode.None) : null;
            float room = 1f;
            for (int x = -2; x <= 2; x++)
                for (int y = -1; y <= 1; y++)
                {
                    Vector3 to = centre + right * (x * size.x * 0.25f) + Vector3.up * (y * size.y * 0.5f);
                    float length = to.magnitude;
                    int n = Physics.RaycastNonAlloc(head.position, to / length, s_Hits, length + k_Margin, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                        if (StandingSpace.IsSolid(s_Hits[i].collider, head.root)) room = Mathf.Min(room, (s_Hits[i].distance - k_Margin) / length);
                    if (boxes == null) continue;
                    foreach (var box in boxes)
                    {
                        var r = (RectTransform)box.transform;
                        if (!new Plane(r.forward, r.position).Raycast(new Ray(head.position, to / length), out float hit) || hit > length + k_Margin) continue;
                        if (r.rect.Contains(r.InverseTransformPoint(head.position + to / length * hit))) room = Mathf.Min(room, (hit - k_Margin) / length);
                    }
                }
            return Mathf.Max(0f, room);
        }
    }
}
