using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ERResponder.UI
{
    /// <summary>
    /// Pause menu. The menu button (left controller; M in the device simulator, P on the keyboard)
    /// opens it about a metre in front of the user and pauses the session. A UI ray pointer appears
    /// on the right controller only while the menu is open; point at a button and pull the trigger.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Pause Menu")]
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] InputActionProperty m_ToggleAction;
        [Tooltip("The world-space canvas shown while paused.")]
        [SerializeField] Canvas m_Menu;
        [Tooltip("UI ray interactor on the right controller, active only while the menu is open.")]
        [SerializeField] GameObject m_RayPointer;
        [Tooltip("The user's head. Uses Camera.main when empty.")]
        [SerializeField] Transform m_Head;
        [SerializeField, Range(0.5f, 2f)] float m_Distance = 1.0f;
        [SerializeField] Button m_ResumeButton;
        [SerializeField] Button m_RestartButton;
        [SerializeField] Button m_QuitButton;

        float m_SavedTimeScale = 1f;

        public InputActionProperty toggleAction { get => m_ToggleAction; set => m_ToggleAction = value; }
        public Canvas menu { get => m_Menu; set => m_Menu = value; }
        public GameObject rayPointer { get => m_RayPointer; set => m_RayPointer = value; }
        public Transform head { get => m_Head; set => m_Head = value; }
        public Button resumeButton { get => m_ResumeButton; set => m_ResumeButton = value; }
        public Button restartButton { get => m_RestartButton; set => m_RestartButton = value; }
        public Button quitButton { get => m_QuitButton; set => m_QuitButton = value; }

        public bool isOpen { get; private set; }

        void Awake()
        {
            SetVisible(false);
            if (m_ResumeButton != null) m_ResumeButton.onClick.AddListener(Close);
            if (m_RestartButton != null) m_RestartButton.onClick.AddListener(Restart);
            if (m_QuitButton != null) m_QuitButton.onClick.AddListener(Quit);
        }

        void OnEnable()
        {
            var action = m_ToggleAction.action;
            if (action == null) return;
            action.performed += OnToggle;
            action.Enable();
        }

        void OnDisable()
        {
            var action = m_ToggleAction.action;
            if (action != null) action.performed -= OnToggle;
            if (isOpen) Close();
        }

        void OnToggle(InputAction.CallbackContext ctx) => Toggle();

        public void Toggle()
        {
            if (isOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (isOpen) return;
            PlaceInFrontOfUser();
            SetVisible(true);
            m_SavedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            isOpen = true;
        }

        public void Close()
        {
            if (!isOpen) return;
            SetVisible(false);
            Time.timeScale = m_SavedTimeScale;
            isOpen = false;
        }

        public void Restart()
        {
            Close();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
        }

        public void Quit()
        {
            Close();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void SetVisible(bool visible)
        {
            if (m_Menu != null) m_Menu.gameObject.SetActive(visible);
            if (m_RayPointer != null) m_RayPointer.SetActive(visible);
        }

        void PlaceInFrontOfUser()
        {
            var head = m_Head != null ? m_Head : (Camera.main != null ? Camera.main.transform : null);
            if (head == null || m_Menu == null) return;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();
            var t = m_Menu.transform;
            t.position = head.position + forward * m_Distance + Vector3.down * 0.1f;
            t.rotation = Quaternion.LookRotation(forward, Vector3.up);
            if (m_Menu.worldCamera == null && Camera.main != null) m_Menu.worldCamera = Camera.main;
        }
    }
}
