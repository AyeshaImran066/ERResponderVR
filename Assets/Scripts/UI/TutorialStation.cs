using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.UI
{
    /// <summary>
    /// Start-of-session tutorial. Teaches the two inputs the whole app uses, on a practice
    /// block: hold GRIP to pick it up, pull TRIGGER to use it, release GRIP to put it down.
    /// Raises <see cref="onCompleted"/> when all three have been done.
    /// </summary>
    [AddComponentMenu("ER Responder/Tutorial Station")]
    public class TutorialStation : MonoBehaviour
    {
        public enum Step { Grip, Trigger, Release, Done }

        [SerializeField] XRGrabInteractable m_PracticeObject;
        [SerializeField] Renderer m_PracticeRenderer;
        [SerializeField] Text m_StepText;
        [SerializeField] Text m_ProgressText;
        [SerializeField] Color m_UsedColor = new Color(0.20f, 0.80f, 0.30f);
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_StepClip;

        public UnityEvent onCompleted = new UnityEvent();

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock m_Block;
        float m_StartTime = -1f;

        public XRGrabInteractable practiceObject { get => m_PracticeObject; set => m_PracticeObject = value; }
        public Renderer practiceRenderer { get => m_PracticeRenderer; set => m_PracticeRenderer = value; }
        public Text stepText { get => m_StepText; set => m_StepText = value; }
        public Text progressText { get => m_ProgressText; set => m_ProgressText = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip stepClip { get => m_StepClip; set => m_StepClip = value; }

        public Step step { get; private set; } = Step.Grip;
        public bool isComplete => step == Step.Done;

        /// <summary>Seconds from the first grab to completion (or so far, while running).</summary>
        public float elapsedSeconds { get; private set; }

        void Awake() => m_Block = new MaterialPropertyBlock();

        void OnEnable()
        {
            if (m_PracticeObject != null)
            {
                m_PracticeObject.selectEntered.AddListener(OnGrabbed);
                m_PracticeObject.selectExited.AddListener(OnReleased);
                m_PracticeObject.activated.AddListener(OnTrigger);
            }
            Show();
        }

        void OnDisable()
        {
            if (m_PracticeObject == null) return;
            m_PracticeObject.selectEntered.RemoveListener(OnGrabbed);
            m_PracticeObject.selectExited.RemoveListener(OnReleased);
            m_PracticeObject.activated.RemoveListener(OnTrigger);
        }

        void Update()
        {
            if (m_StartTime >= 0f && step != Step.Done) elapsedSeconds = Time.time - m_StartTime;
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (m_StartTime < 0f) m_StartTime = Time.time;
            if (step == Step.Grip) Advance(Step.Trigger);
        }

        void OnTrigger(ActivateEventArgs args)
        {
            if (step != Step.Trigger) return;
            if (m_PracticeRenderer != null)
            {
                m_PracticeRenderer.GetPropertyBlock(m_Block);
                m_Block.SetColor(k_BaseColor, m_UsedColor);
                m_PracticeRenderer.SetPropertyBlock(m_Block);
            }
            Advance(Step.Release);
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (step == Step.Release) Advance(Step.Done);
        }

        void Advance(Step next)
        {
            step = next;
            if (m_Audio != null && m_StepClip != null) m_Audio.PlayOneShot(m_StepClip);
            Show();
            if (next == Step.Done) onCompleted.Invoke();
        }

        /// <summary>Starts the tutorial again from the first step.</summary>
        public void Restart()
        {
            step = Step.Grip;
            m_StartTime = -1f;
            elapsedSeconds = 0f;
            if (m_PracticeRenderer != null) m_PracticeRenderer.SetPropertyBlock(null);
            Show();
        }

        void Show()
        {
            if (m_StepText != null)
            {
                switch (step)
                {
                    case Step.Grip:
                        m_StepText.text = "Look at the orange block in front of you. Reach for it and hold GRIP (side button) to pick it up.";
                        break;
                    case Step.Trigger:
                        m_StepText.text = "Keep holding GRIP. Now pull the TRIGGER (index finger) to use it.";
                        break;
                    case Step.Release:
                        m_StepText.text = "Let go of GRIP to put the block down.";
                        break;
                    default:
                        m_StepText.text = "Done. GRIP picks up, TRIGGER uses. To move, push a THUMBSTICK forward to aim and let go to teleport; flick it sideways to turn. Raise your LEFT hand and look at it for the next step. Go to the first patient.";
                        break;
                }
            }
            if (m_ProgressText != null)
                m_ProgressText.text = step == Step.Done ? "Tutorial complete" : $"Step {(int)step + 1} of 3";
        }
    }
}
