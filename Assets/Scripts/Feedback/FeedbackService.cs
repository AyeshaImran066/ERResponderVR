using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Feedback
{
    /// <summary>
    /// One place for the "correct" and "wrong" cues the report promises, so every instrument
    /// feels the same:
    /// <list type="bullet">
    /// <item><see cref="CorrectStep"/>: short haptic pulse and a click.</item>
    /// <item><see cref="WrongStep"/>: double buzz, buzz sound and a red outline for a moment.</item>
    /// <item><see cref="ShowValid"/>: green outline while an object is in a valid snap zone.</item>
    /// </list>
    /// Lives in ER_Persistent. The static methods are safe to call from anywhere, even with no
    /// service in the scene (then the outline and haptics still work, only the sound is skipped).
    /// Musab's SocketIndicator already plays the click/buzz on sockets; SnapOutlineFeedback adds
    /// the outlines there, so sockets don't need to call this directly.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Feedback Service")]
    public class FeedbackService : MonoBehaviour
    {
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_CorrectClip;
        [SerializeField] AudioClip m_WrongClip;
        [SerializeField] Material m_ValidOutline;
        [SerializeField] Material m_WrongOutline;
        [SerializeField, Range(0.2f, 3f)] float m_WrongOutlineSeconds = 0.8f;

        static FeedbackService s_Instance;
        static Material s_FallbackValid, s_FallbackWrong;

        public static FeedbackService instance => s_Instance;

        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip correctClip { get => m_CorrectClip; set => m_CorrectClip = value; }
        public AudioClip wrongClip { get => m_WrongClip; set => m_WrongClip = value; }
        public Material validOutlineMaterial { get => m_ValidOutline; set => m_ValidOutline = value; }
        public Material wrongOutlineMaterial { get => m_WrongOutline; set => m_WrongOutline = value; }

        internal static Material validOutline =>
            s_Instance != null && s_Instance.m_ValidOutline != null ? s_Instance.m_ValidOutline
                : s_FallbackValid != null ? s_FallbackValid : (s_FallbackValid = MakeFallback(new Color(0.2f, 0.85f, 0.3f)));

        internal static Material wrongOutline =>
            s_Instance != null && s_Instance.m_WrongOutline != null ? s_Instance.m_WrongOutline
                : s_FallbackWrong != null ? s_FallbackWrong : (s_FallbackWrong = MakeFallback(new Color(0.92f, 0.18f, 0.15f)));

        static float wrongSeconds => s_Instance != null ? s_Instance.m_WrongOutlineSeconds : 0.8f;

        void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Debug.LogWarning("[FeedbackService] More than one in the scene; keeping the first.", this);
                enabled = false;
                return;
            }
            s_Instance = this;
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
        }

        /// <summary>The user did the right thing: short pulse to the hand and a click at the target.</summary>
        public static void CorrectStep(GameObject target, XRBaseInputInteractor hand, bool playSound = true)
        {
            InstrumentFeedback.Pulse(hand, 0.6f, 0.1f);
            if (playSound) Play(s_Instance != null ? s_Instance.m_CorrectClip : null, target);
            if (target != null) Outline(target).SetValid(false);
        }

        /// <summary>The user did the wrong thing: double buzz, buzz sound and a brief red outline on the target.</summary>
        public static void WrongStep(GameObject target, XRBaseInputInteractor hand, bool playSound = true, bool haptics = true)
        {
            if (target != null) Outline(target).FlashWrong(wrongSeconds);
            if (haptics)
            {
                MonoBehaviour host = s_Instance != null && s_Instance.isActiveAndEnabled ? s_Instance
                    : target != null ? Outline(target) : null;
                InstrumentFeedback.DoubleBuzz(host, hand);
            }
            if (playSound) Play(s_Instance != null ? s_Instance.m_WrongClip : null, target);
        }

        /// <summary>Shows or hides the green "you can snap/drop here" outline on the target.</summary>
        public static void ShowValid(GameObject target, bool show)
        {
            if (target == null) return;
            if (!show && target.GetComponent<OutlineHighlight>() == null) return;
            Outline(target).SetValid(show);
        }

        static OutlineHighlight Outline(GameObject target)
        {
            var o = target.GetComponent<OutlineHighlight>();
            return o != null ? o : target.AddComponent<OutlineHighlight>();
        }

        static void Play(AudioClip clip, GameObject at)
        {
            if (clip == null || s_Instance == null || s_Instance.m_Audio == null) return;
            if (at != null) s_Instance.m_Audio.transform.position = at.transform.position;
            s_Instance.m_Audio.PlayOneShot(clip);
        }

        static Material MakeFallback(Color c)
        {
            var shader = Shader.Find("ERResponder/Outline");
            if (shader == null) return null;
            var m = new Material(shader) { name = "OutlineFallback" };
            m.SetColor("_OutlineColor", c);
            return m;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;
    }
}
