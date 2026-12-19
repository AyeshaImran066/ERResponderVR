using ERResponder.Session;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.Comfort
{
    /// <summary>
    /// A large opaque panel that floats in front of the user and says what to do next. It appears at the
    /// start, whenever the step changes, and when something goes wrong (for example a dressing brought to a
    /// wound that is not clean yet), then goes away after a few seconds.
    /// </summary>
    [DisallowMultipleComponent]
    public class StepHud : MonoBehaviour
    {
        const float k_Scale = 0.001f;
        const float k_Width = 1000f, k_Height = 330f;
        const float k_Distance = 1.3f;

        static StepHud s_Instance;

        Canvas m_Canvas;
        Image m_Background;
        Text m_Title, m_Body;
        Transform m_Head;
        TutorialStation m_Tutorial;
        string m_LastTitle;
        float m_ShowUntil, m_ToastUntil, m_NextCompose;
        string m_ToastText;
        bool m_Placed;

        public static void Ensure()
        {
            if (s_Instance != null) return;
            var go = new GameObject("Step HUD");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<StepHud>();
        }

        /// <summary>Shows a red "check this" message in front of the user for a few seconds.</summary>
        public static void Toast(string message, float seconds = 6f)
        {
            Ensure();
            s_Instance.m_ToastText = message;
            s_Instance.m_ToastUntil = Time.unscaledTime + seconds;
        }

        void Awake()
        {
            m_Canvas = gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)transform).sizeDelta = new Vector2(k_Width, k_Height);
            transform.localScale = Vector3.one * k_Scale;

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(transform, false);
            var r = (RectTransform)bg.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            m_Background = bg.GetComponent<Image>();

            m_Title = MakeText("Title", 54, FontStyle.Bold, new Color(1f, 0.85f, 0.2f), new Vector2(24f, -16f), new Vector2(k_Width - 48f, 80f));
            m_Body = MakeText("Body", 40, FontStyle.Normal, Color.white, new Vector2(24f, -100f), new Vector2(k_Width - 48f, k_Height - 110f));
            m_Canvas.enabled = false;
            m_ShowUntil = Time.unscaledTime + 14f;   // welcome message first
        }

        Text MakeText(string name, int size, FontStyle style, Color colour, Vector2 topLeft, Vector2 extent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = topLeft;
            r.sizeDelta = extent;
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.fontStyle = style; t.color = colour;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        void LateUpdate()
        {
            if (m_Head == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                m_Head = cam.transform;
            }
            float now = Time.unscaledTime;

            if (now >= m_NextCompose)
            {
                m_NextCompose = now + 0.5f;
                if (m_Tutorial == null) m_Tutorial = FindAnyObjectByType<TutorialStation>();
                WristGuide.Compose(m_Tutorial, out string title, out string body);
                if (title != m_LastTitle)
                {
                    if (m_LastTitle != null) m_ShowUntil = now + 14f;
                    m_LastTitle = title;
                    int cut = body.IndexOf("\n\n");
                    string shortBody = cut > 0 ? body.Substring(0, cut) : body;
                    m_Stored = (title, shortBody + "\n(Raise your LEFT hand and look at it for the full guide.)");
                }
            }

            // Once the procedure is complete the ending screen has the floor; the last step would sit in front of it.
            var rec = SessionData.current;
            if (rec != null && rec.isProcedureComplete && rec.showEndScreen) m_ShowUntil = now;

            bool toast = now < m_ToastUntil;
            bool show = toast || now < m_ShowUntil;
            m_Canvas.enabled = show;
            if (!show) { m_Placed = false; return; }

            if (toast)
            {
                m_Background.color = new Color(0.45f, 0.06f, 0.06f, 1f);
                m_Title.text = "CHECK THIS";
                m_Title.color = Color.white;
                m_Body.text = m_ToastText;
            }
            else
            {
                m_Background.color = new Color(0.07f, 0.10f, 0.14f, 1f);
                m_Title.color = new Color(1f, 0.85f, 0.2f);
                if (now < m_StartHint)
                {
                    m_Title.text = "WELCOME TO THE ER";
                    m_Body.text = "MOVE: push a THUMBSTICK forward, point at the floor, let go to teleport.\nTURN: flick a thumbstick left or right (small steps).\nGRIP picks up. TRIGGER uses.";
                }
                else
                {
                    m_Title.text = m_Stored.title ?? "";
                    m_Body.text = m_Stored.body ?? "";
                }
            }

            Vector3 flat = m_Head.forward; flat.y = 0f;
            flat = flat.sqrMagnitude < 0.01f ? Vector3.forward : flat.normalized;
            Vector3 target = m_Head.position + flat * k_Distance + Vector3.down * 0.3f;
            transform.position = m_Placed ? Vector3.Lerp(transform.position, target, 4f * Time.unscaledDeltaTime) : target;
            m_Placed = true;
            Vector3 away = transform.position - m_Head.position;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        (string title, string body) m_Stored;
        float m_StartHint => m_StartedAt + 9f;
        float m_StartedAt = -999f;

        void Start() { m_StartedAt = Time.unscaledTime; }
    }
}
