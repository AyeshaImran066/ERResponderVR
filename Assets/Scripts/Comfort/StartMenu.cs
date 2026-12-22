using System.Collections.Generic;
using ERResponder.Session;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ERResponder.Comfort
{
    /// <summary>
    /// The welcome screen. It opens when the game starts (and after Restart) and stays until the user presses START.
    /// It also holds the help pages: how to play, what each instrument is for, and which tag colour to use.
    /// B or Y on the controllers opens it again at any time. Point the right hand at a button and pull the trigger.
    /// </summary>
    [DisallowMultipleComponent]
    public class StartMenu : MonoBehaviour
    {
        const float W = 1400f, H = 960f, k_Distance = 1.7f, k_Scale = 0.00115f;
        const float k_ComeAlong = 0.6f;   // metres the user may move before the menu follows

        static StartMenu s_Instance;

        Canvas m_Canvas;
        readonly Dictionary<string, GameObject> m_Pages = new Dictionary<string, GameObject>();
        readonly List<Button> m_Tabs = new List<Button>();
        InputAction m_Toggle;
        PauseMenu m_Pause;
        Text m_StartLabel, m_MoveLabel;
        GameObject m_Skip;
        bool m_Started, m_Welcomed;
        Vector3 m_PlacedFor;
        float m_MovementClicked = -1f;

        public static bool isOpen => s_Instance != null && s_Instance.m_Canvas.enabled;

        /// <summary>True once START has been pressed in this session.</summary>
        public static bool hasStarted => s_Instance == null || s_Instance.m_Started;

        public static void Ensure()
        {
            if (s_Instance != null) return;
            var go = new GameObject("Start Menu");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<StartMenu>();
        }

        /// <summary>Shows the welcome page again, for a new session.</summary>
        public static void ShowWelcome()
        {
            Ensure();
            s_Instance.m_Started = false;
            s_Instance.m_Welcomed = true;
            s_Instance.Open("Welcome");
        }

        /// <summary>Does what the START button does (for tests).</summary>
        public static void Begin() { if (s_Instance != null && !s_Instance.m_Started) s_Instance.OnStart(); }

        public static void CloseMenu() { if (s_Instance != null) s_Instance.Close(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        void Awake()
        {
            m_Canvas = PanelBuilder.Canvas(gameObject, new Vector2(W, H), k_Scale, true);
            Build();
            SetVisible(false);

            m_Toggle = new InputAction("Help Menu", InputActionType.Button);
            m_Toggle.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            m_Toggle.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
            m_Toggle.AddBinding("<Keyboard>/h");
            m_Toggle.performed += _ => Toggle();
            m_Toggle.Enable();
        }

        void OnDestroy() { m_Toggle?.Disable(); m_Toggle?.Dispose(); }

        void Toggle()
        {
            if (m_Pause != null && m_Pause.isOpen) return;
            if (!isOpen) Open(m_Started ? "Tag colours" : "Welcome");
            else if (m_Started) Close();
        }

        void Open(string page)
        {
            m_StartLabel.text = m_Started ? "BACK TO THE GAME" : "START";
            m_Skip.SetActive(!m_Started);
            ShowPage(page);
            SetVisible(true);
            PlaceInFront();
        }

        void Close() => SetVisible(false);

        void SetVisible(bool on)
        {
            m_Canvas.enabled = on;
            GetComponent<TrackedDeviceGraphicRaycaster>().enabled = on;
            if (!on && m_Pause != null && !m_Pause.isOpen && m_Pause.rayPointer != null) m_Pause.rayPointer.SetActive(false);
        }

        void PlaceInFront()
        {
            var cam = Camera.main;
            if (cam == null) return;
            m_Canvas.worldCamera = cam;
            m_PlacedFor = cam.transform.position;
            PanelSpace.Place((RectTransform)transform, cam.transform, Vector3.one * k_Scale, k_Distance, 0.05f);
        }

        /// <summary>Called when the user has been moved (recentred), so the menu is in front of them again.</summary>
        public static void Reposition() { if (isOpen) s_Instance.PlaceInFront(); }

        void LateUpdate()
        {
            if (m_Pause == null) m_Pause = FindAnyObjectByType<PauseMenu>();
            // Pausing closes this menu. Before START it has to come back, or the user is left without a way to begin.
            if (!m_Canvas.enabled && m_Welcomed && !m_Started && (m_Pause == null || !m_Pause.isOpen)) Open("Welcome");
            if (!m_Canvas.enabled) return;
            if (m_Pause != null && m_Pause.isOpen) { SetVisible(false); return; }
            // The pause menu's pointer ray does the pointing here too.
            if (m_Pause != null && m_Pause.rayPointer != null && !m_Pause.rayPointer.activeSelf) m_Pause.rayPointer.SetActive(true);
            // Walked away or turned round: bring the menu along.
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 to = transform.position - cam.transform.position;
            if ((cam.transform.position - m_PlacedFor).magnitude > k_ComeAlong || Vector3.Angle(Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up)) > 75f) PlaceInFront();
        }

        // ---------------------------------------------------------------- content

        void Build()
        {
            PanelBuilder.Fill("Background", transform, PanelBuilder.Navy);
            PanelBuilder.Box("Header", transform, 0, 0, W, 130, PanelBuilder.Teal);
            PanelBuilder.Label("Title", transform, 40, 0, W - 80, 130, "ER RESPONDER VR", 68, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);

            Page("Welcome",
                "Welcome, doctor.\n\n" +
                "Four patients have just arrived. Find out who needs help first.\n\n" +
                "<b>1.</b>  Check each patient with the instruments on the trolley.\n" +
                "<b>2.</b>  Put a colour tag on each patient's left wrist.\n" +
                "<b>3.</b>  Go to the Trauma Bay, clean the wound and dress it.\n\n" +
                "New here? Read <b>How to play</b> first, then press START.\n" +
                "To press a button: point your RIGHT hand at it and pull the TRIGGER.");
            Page("How to play",
                "<b>LEFT STICK</b>   " + "push forward, aim at the floor, let go to move there\n" +
                "<b>RIGHT STICK</b>   flick left or right to turn\n" +
                "<b>GRIP</b> (side button)   hold to pick up, let go to put down\n" +
                "<b>TRIGGER</b> (index finger)   use the tool you are holding\n" +
                "<b>A or X</b>   show the current step again\n" +
                "<b>B or Y</b>   open or close this help\n" +
                "<b>MENU</b> (left hand)   pause, restart or quit\n\n" +
                "Dropped something? It stays on the floor. Point at it and hold GRIP.\n" +
                "Move with the stick, not by walking around the room.\n" +
                "View wrong or feeling lost? Hold the Meta button to recentre.");
            Page("Instruments",
                "<b>Penlight</b>   TRIGGER turns it on. Healthy pupils get smaller in the light.\n" +
                "<b>Pulse oximeter</b>   clip it on the fingertip. Shows oxygen (SpO2) and pulse.\n" +
                "<b>BP cuff and bulb</b>   cuff on the upper arm, then squeeze the bulb past 200 and wait.\n" +
                "<b>Stethoscope</b>   put it on the chest to hear the heart and lungs.\n" +
                "<b>Colour tag</b>   put it on the LEFT WRIST.\n\n" +
                "<b>Trauma Bay:</b>  gloves, cotton in the forceps, pyodine, wound, yellow bin, bandage.\n\n" +
                "A grey dot on the patient shows where an instrument goes. It turns green when you are close enough: let go of GRIP.");
            Page("Tag colours", SessionGuide.TagRules +
                "\n\nCheck RED first, then YELLOW. If neither fits, it is GREEN.\nBreathing is the RR number on the monitor beside the bed.\n\n" +
                "Put the tag on the patient's LEFT WRIST. Wrong colour? Take it off and use another one.");

            string[] tabs = { "Welcome", "How to play", "Instruments", "Tag colours" };
            for (int i = 0; i < tabs.Length; i++)
            {
                string page = tabs[i];
                m_Tabs.Add(PanelBuilder.Button(page, transform, 40 + i * 333, 160, 320, 80, PanelBuilder.Slate, () => ShowPage(page), out _));
            }
            PanelBuilder.Button("START", transform, 40, H - 120, 480, 90, PanelBuilder.Green, OnStart, out m_StartLabel);
            m_Skip = PanelBuilder.Button("SKIP PRACTICE", transform, 540, H - 120, 360, 90, PanelBuilder.Slate, OnSkip, out _).gameObject;
            PanelBuilder.Button("MOVE", transform, 920, H - 120, 440, 90, PanelBuilder.Slate, OnMovement, out m_MoveLabel);
            RefreshMovement();
        }

        void Page(string name, string text)
        {
            var go = new GameObject(name, typeof(RectTransform));
            PanelBuilder.Place(go, transform, 40, 265, W - 80, H - 400);
            PanelBuilder.Label("Text", go.transform, 0, 0, W - 80, H - 400, text, 37, FontStyle.Normal, Color.white);
            m_Pages[name] = go;
        }

        void ShowPage(string name)
        {
            foreach (var p in m_Pages) p.Value.SetActive(p.Key == name);
            int i = 0;
            foreach (var key in m_Pages.Keys)
            {
                var c = m_Tabs[i].colors;
                c.normalColor = c.selectedColor = key == name ? PanelBuilder.Teal : PanelBuilder.Slate;
                m_Tabs[i++].colors = c;
            }
        }

        void OnStart()
        {
            if (!m_Started)
            {
                ComfortRig.Recentre();   // the headset is certainly being worn now
                if (SessionData.instance != null) SessionData.instance.StartClock();   // reading this page is not part of the session
            }
            m_Started = true;
            Close();
            StepHud.ShowStep();
        }

        void OnSkip() { SessionGuide.practiceSkipped = true; OnStart(); }

        void OnMovement()
        {
            // The hand's own ray and the menu ray can both press the button on one pull of the trigger.
            if (Time.unscaledTime - m_MovementClicked < 0.4f) return;
            m_MovementClicked = Time.unscaledTime;
            ComfortRig.walk = !ComfortRig.walk;
            RefreshMovement();
        }

        void RefreshMovement() => m_MoveLabel.text = ComfortRig.walk ? "MOVE: SLOW WALK" : "MOVE: TELEPORT";
    }
}
