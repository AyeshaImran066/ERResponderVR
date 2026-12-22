using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Turns the oximeter's screen in quarter turns so that it reads upright from wherever the user stands: the finger
    /// may point towards, away from or across the user. Seen from the side the two values sit next to each other.
    /// </summary>
    [RequireComponent(typeof(PulseOximeter))]
    [DisallowMultipleComponent]
    public class OximeterScreen : MonoBehaviour
    {
        const float k_Margin = 0.15f;   // how much better another direction must be, so the screen does not flicker
        const int k_SidewaysFont = 22;

        struct Rest { public RectTransform rect; public Vector2 min, max, position, size; public int font; }

        PulseOximeter m_Oximeter;
        RectTransform m_Screen;
        Quaternion m_RestRotation;
        Vector2 m_RestSize;
        Rest[] m_Rest;
        int m_Quarter;

        void Awake()
        {
            m_Oximeter = GetComponent<PulseOximeter>();
            var canvas = m_Oximeter.spo2Text != null ? m_Oximeter.spo2Text.canvas : null;
            if (canvas == null) { enabled = false; return; }
            m_Screen = (RectTransform)canvas.transform;
            m_RestRotation = m_Screen.localRotation;
            m_RestSize = m_Screen.sizeDelta;

            string[] names = { "SpO2Value", "SpO2Caption", "PulseValue", "PulseCaption", "PulseMarker" };
            m_Rest = new Rest[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var r = m_Screen.Find(names[i]) as RectTransform;
                if (r == null) { enabled = false; return; }
                var text = r.GetComponent<Text>();
                m_Rest[i] = new Rest { rect = r, min = r.anchorMin, max = r.anchorMax, position = r.anchoredPosition, size = r.sizeDelta, font = text != null ? text.fontSize : 0 };
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            int best = 0;
            if (m_Oximeter.isOnFinger)
            {
                Quaternion rest = m_Screen.parent.rotation * m_RestRotation;
                Vector3 away = Vector3.ProjectOnPlane(m_Screen.position - cam.transform.position, rest * Vector3.forward).normalized;
                best = m_Quarter;
                float bestDot = Upright(rest, m_Quarter, away) + k_Margin;
                for (int q = 0; q < 4; q++)
                {
                    float dot = Upright(rest, q, away);
                    if (dot > bestDot) { best = q; bestDot = dot; }
                }
            }
            if (best == m_Quarter) return;
            m_Quarter = best;
            m_Screen.localRotation = m_RestRotation * Quaternion.Euler(0f, 0f, 90f * best);
            Arrange(best % 2 == 1);
        }

        static float Upright(Quaternion rest, int quarter, Vector3 away) =>
            Vector3.Dot(rest * Quaternion.Euler(0f, 0f, 90f * quarter) * Vector3.up, away);

        void Arrange(bool sideways)
        {
            m_Screen.sizeDelta = sideways ? new Vector2(m_RestSize.y, m_RestSize.x) : m_RestSize;
            foreach (var r in m_Rest) Set(r.rect, r.min, r.max, r.position, r.size, r.font);
            if (!sideways) return;
            // SpO2 on the left half, pulse on the right half.
            Set(m_Rest[0].rect, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(-1f, 0f), new Vector2(-4f, -16f), k_SidewaysFont);
            Set(m_Rest[1].rect, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(2f, 0f), new Vector2(-4f, -8f), m_Rest[1].font);
            Set(m_Rest[2].rect, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 0f), new Vector2(-2f, -16f), k_SidewaysFont);
            Set(m_Rest[3].rect, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(2f, 0f), new Vector2(-4f, -8f), m_Rest[3].font);
            Set(m_Rest[4].rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(7f, 34f), m_Rest[4].size, 0);
        }

        static void Set(RectTransform r, Vector2 min, Vector2 max, Vector2 position, Vector2 size, int font)
        {
            r.anchorMin = min; r.anchorMax = max; r.anchoredPosition = position; r.sizeDelta = size;
            if (font > 0) r.GetComponent<Text>().fontSize = font;
        }
    }
}
