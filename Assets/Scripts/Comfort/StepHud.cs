using System.Linq;
using ERResponder.Session;
using ERResponder.Triage;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ERResponder.Comfort
{
    /// <summary>
    /// The panel that floats in front of the user and says what to do next. It appears when the step changes, when a
    /// tag is in the hand (with the colour rules) and, in red, when something was done wrong. It goes away after a while;
    /// A or X on the controllers brings it back or hides it.
    /// </summary>
    [DisallowMultipleComponent]
    public class StepHud : MonoBehaviour
    {
        const float k_Scale = 0.00085f, k_Width = 1050f, k_Margin = 28f;
        const float k_Distance = 1.3f;
        const float k_StepSeconds = 20f;
        const float k_PracticeSeconds = 8f;   // the practice stand has its own panel, which this one would cover

        static StepHud s_Instance;

        Canvas m_Canvas;
        Image m_Background;
        Text m_Title, m_Body;
        InputAction m_Toggle;
        TutorialStation m_Tutorial;
        string m_LastStep, m_StepTitle = "", m_StepBody = "";
        string m_ToastText, m_ToastTitle;
        Color m_ToastColour;
        float m_ShowUntil, m_ToastUntil, m_NextPoll, m_NextRoom, m_Room = 1f, m_RoomTarget = 1f;
        bool m_Placed, m_TagInHand;

        static readonly Color k_Red = new Color(0.45f, 0.06f, 0.06f, 1f);

        public static void Ensure()
        {
            if (s_Instance != null) return;
            var go = new GameObject("Step HUD");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<StepHud>();
        }

        /// <summary>Shows a red "check this" message in front of the user for a few seconds.</summary>
        public static void Toast(string message, float seconds = 6f) => Show("CHECK THIS", message, seconds, k_Red);

        /// <summary>Shows a green message: something went well, and what comes next.</summary>
        public static void Info(string message, float seconds = 6f) => Show("WELL DONE", message, seconds, PanelBuilder.Green);

        /// <summary>Shows a plain message, unless something more important is on the panel.</summary>
        public static void Note(string title, string message, float seconds = 6f)
        {
            Ensure();
            if (Time.unscaledTime >= s_Instance.m_ToastUntil) Show(title, message, seconds, PanelBuilder.Teal);
        }

        static void Show(string title, string message, float seconds, Color colour)
        {
            Ensure();
            s_Instance.m_ToastTitle = title;
            s_Instance.m_ToastText = message;
            s_Instance.m_ToastColour = colour;
            s_Instance.m_ToastUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Shows the current step now.</summary>
        public static void ShowStep()
        {
            Ensure();
            s_Instance.m_ShowUntil = Time.unscaledTime + s_Instance.StepSeconds();
            s_Instance.m_NextPoll = 0f;
        }

        float StepSeconds() => SessionGuide.Current(m_Tutorial) == SessionGuide.Step.Practice ? k_PracticeSeconds : k_StepSeconds;

        /// <summary>Forgets everything, for a new session.</summary>
        public static void ResetForNewSession()
        {
            if (s_Instance == null) return;
            s_Instance.m_LastStep = null;
            s_Instance.m_ToastUntil = s_Instance.m_ShowUntil = 0f;
            s_Instance.m_Tutorial = null;
            s_Instance.m_TagInHand = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        void Awake()
        {
            m_Canvas = PanelBuilder.Canvas(gameObject, new Vector2(k_Width, 300f), k_Scale, false);
            m_Background = PanelBuilder.Fill("Background", transform, PanelBuilder.Navy);
            m_Title = PanelBuilder.Label("Title", transform, k_Margin, 18, k_Width - 2 * k_Margin, 70, "", 50, FontStyle.Bold, PanelBuilder.Yellow);
            m_Body = PanelBuilder.Label("Body", transform, k_Margin, 92, k_Width - 2 * k_Margin, 200, "", 38, FontStyle.Normal, Color.white);
            m_Canvas.enabled = false;

            m_Toggle = new InputAction("Show Step", InputActionType.Button);
            m_Toggle.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            m_Toggle.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
            m_Toggle.AddBinding("<Keyboard>/j");
            m_Toggle.performed += _ => { if (m_Canvas.enabled) m_ShowUntil = m_ToastUntil = 0f; else ShowStep(); };
            m_Toggle.Enable();
        }

        void OnDestroy() { m_Toggle?.Disable(); m_Toggle?.Dispose(); }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float now = Time.unscaledTime;

            if (now >= m_NextPoll)
            {
                m_NextPoll = now + 0.3f;
                if (m_Tutorial == null) m_Tutorial = FindAnyObjectByType<TutorialStation>();
                SessionGuide.Compose(m_Tutorial, out m_StepTitle, out m_StepBody);
                string key = m_StepTitle + m_StepBody;
                if (key != m_LastStep) { m_LastStep = key; m_ShowUntil = now + StepSeconds(); }
                m_TagInHand = FindObjectsByType<TriageTag>(FindObjectsSortMode.None)
                    .Any(t => t.TryGetComponent<ERResponder.Instruments.Instrument>(out var i) && i.isHeld);
            }

            // Once the session has ended the ending screen has the floor; this panel would sit in front of it.
            var rec = SessionData.current;
            bool ended = rec != null && rec.hasEnded && rec.showEndScreen;

            bool toast = now < m_ToastUntil;
            bool show = !ended && !StartMenu.isOpen && Time.timeScale > 0f && (toast || m_TagInHand || (StartMenu.hasStarted && now < m_ShowUntil));
            m_Canvas.enabled = show;
            if (!show) { m_Placed = false; return; }

            if (toast) Fill(m_ToastTitle, m_ToastText, m_ToastColour, Color.white);
            else if (m_TagInHand) Fill("WHICH TAG?", SessionGuide.TagRules, PanelBuilder.Navy, PanelBuilder.Yellow);
            else Fill(m_StepTitle, m_StepBody + "\n<size=28><color=#9fc3cf>A or X: hide or show this     B or Y: help</color></size>", PanelBuilder.Navy, PanelBuilder.Yellow);

            var head = cam.transform;
            Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            flat = flat.sqrMagnitude < 0.01f ? Vector3.forward : flat.normalized;
            // The tag rules sit above the line of sight, so the wrist stays visible.
            float up = m_TagInHand && !toast ? 0.32f : -0.28f;
            // Near a wall or curtain it comes closer and shrinks, so it is never inside something.
            if (now >= m_NextRoom || !m_Placed)
            {
                m_NextRoom = now + 0.15f;
                m_RoomTarget = Mathf.Clamp(PanelSpace.Room(head, flat, ((RectTransform)transform).sizeDelta * k_Scale, k_Distance, -up, false), 0.3f, 1f);
            }
            m_Room = m_Placed ? Mathf.Lerp(m_Room, m_RoomTarget, 8f * Time.unscaledDeltaTime) : m_RoomTarget;
            transform.localScale = Vector3.one * (k_Scale * m_Room);
            Vector3 target = head.position + (flat * k_Distance + Vector3.up * up) * m_Room;
            transform.position = m_Placed ? Vector3.Lerp(transform.position, target, 4f * Time.unscaledDeltaTime) : target;
            m_Placed = true;
            Vector3 away = transform.position - head.position;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        // The panel is always as tall as its text, so nothing can run off it.
        void Fill(string title, string body, Color background, Color titleColour)
        {
            m_Background.color = background;
            m_Title.color = titleColour;
            if (m_Title.text == title && m_Body.text == body) return;
            m_Title.text = title;
            m_Body.text = body;
            float h = m_Body.preferredHeight;
            m_Body.rectTransform.sizeDelta = new Vector2(k_Width - 2 * k_Margin, h);
            ((RectTransform)transform).sizeDelta = new Vector2(k_Width, 92f + h + k_Margin);
        }
    }
}
