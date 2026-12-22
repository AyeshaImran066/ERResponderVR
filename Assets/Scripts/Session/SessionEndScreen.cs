using ERResponder.Comfort;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.Session
{
    /// <summary>
    /// The completion screen. A world-space canvas (legacy UI Text, the same style as the pause menu) that stays
    /// hidden until <see cref="SessionData.sessionEnded"/> fires, then appears once about a metre in front of the
    /// user, facing them, and shows the session summary. It has no buttons, so it needs no ray or EventSystem:
    /// the footer points to the pause menu (Restart / Quit). It never shows twice in one session.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Session End Screen")]
    public class SessionEndScreen : MonoBehaviour
    {
        [Tooltip("The world-space canvas shown at the end.")]
        [SerializeField] Canvas m_Canvas;
        [SerializeField] Text m_Title;
        [SerializeField] Text m_Body;
        [SerializeField] Text m_Footer;
        [Tooltip("The user's head. Uses Camera.main when empty.")]
        [SerializeField] Transform m_Head;
        [Tooltip("Used when the session has no SessionSettings.")]
        [SerializeField, Range(0.6f, 2.5f)] float m_Distance = 1.1f;

        bool m_Shown;
        Vector3 m_FullScale;
        PauseMenu m_Pause;

        public Canvas canvas { get => m_Canvas; set => m_Canvas = value; }
        public Text titleText { get => m_Title; set => m_Title = value; }
        public Text bodyText { get => m_Body; set => m_Body = value; }
        public Text footerText { get => m_Footer; set => m_Footer = value; }
        public Transform head { get => m_Head; set => m_Head = value; }

        public bool isShown => m_Shown;

        void Awake()
        {
            if (m_Canvas == null) m_Canvas = GetComponentInChildren<Canvas>(true);
            if (m_Canvas == null) Debug.LogWarning("[SessionEndScreen] No Canvas assigned or under this object; the ending screen cannot be shown.", this);
            if (m_Body == null) Debug.LogWarning("[SessionEndScreen] No Body Text assigned; the summary will not be shown.", this);
            if (m_Canvas != null) m_FullScale = m_Canvas.transform.localScale;
            SetVisible(false);
        }

        // One panel at a time: the results make way for the help and pause menus.
        void LateUpdate()
        {
            if (!m_Shown || m_Canvas == null) return;
            if (m_Pause == null) m_Pause = FindAnyObjectByType<PauseMenu>();
            bool visible = !StartMenu.isOpen && (m_Pause == null || !m_Pause.isOpen);
            if (m_Canvas.gameObject.activeSelf != visible) SetVisible(visible);
        }

        void OnEnable() => SessionData.sessionEnded += OnSessionEnded;
        void OnDisable() => SessionData.sessionEnded -= OnSessionEnded;

        void Start()
        {
            // Enabled after the session already ended (e.g. loaded late): show it now.
            var record = SessionData.current;
            if (record != null && record.hasEnded) OnSessionEnded(record);
        }

        void OnSessionEnded(SessionRecord record)
        {
            if (m_Shown || record == null || !record.showEndScreen) return;
            Show(record);
        }

        /// <summary>Shows the summary of <paramref name="record"/>. Only the first call does anything.</summary>
        public void Show(SessionRecord record)
        {
            if (m_Shown || record == null) return;
            m_Shown = true;

            if (m_Title != null) m_Title.text = record.isProcedureComplete ? "Procedure complete" : "Session ended";
            if (m_Body != null)
            {
                string scenario = string.IsNullOrEmpty(record.scenarioName) ? "" : record.scenarioName + "\n\n";
                m_Body.text = scenario + record.BuildSummary();
            }
            if (m_Footer != null) m_Footer.text = "Press the menu button to restart or quit.";

            var settings = SessionData.instance != null ? SessionData.instance.settings : null;
            PlaceInFrontOfUser(settings != null ? settings.endScreenDistance : m_Distance);
            SetVisible(true);
        }

        void SetVisible(bool visible)
        {
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(visible);
        }

        void PlaceInFrontOfUser(float distance)
        {
            var head = m_Head != null ? m_Head : (Camera.main != null ? Camera.main.transform : null);
            if (head == null || m_Canvas == null) return;   // stays where the builder put it
            PanelSpace.Place((RectTransform)m_Canvas.transform, head, m_FullScale, distance, 0.05f);
            if (m_Canvas.worldCamera == null && Camera.main != null) m_Canvas.worldCamera = Camera.main;
        }
    }
}
