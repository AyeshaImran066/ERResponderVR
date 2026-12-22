using System.Linq;
using ERResponder.UI;
using UnityEngine;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Stethoscope chest piece. While it is seated on a chest socket it plays that patient's
    /// heart and lung sounds straight into both ears (not positioned in the room), which is
    /// how a real stethoscope is heard. Lifting it off fades the sounds out.
    /// </summary>
    [RequireComponent(typeof(Instrument))]
    [AddComponentMenu("ER Responder/Stethoscope")]
    public class Stethoscope : MonoBehaviour, IBedsideReadingProvider
    {
        [SerializeField] AudioSource m_HeartSource;
        [SerializeField] AudioSource m_LungSource;
        [Tooltip("Used when the patient has no PatientSounds component.")]
        [SerializeField] AudioClip m_DefaultHeartClip;
        [SerializeField] AudioClip m_DefaultLungClip;
        [SerializeField, Range(0f, 1f)] float m_HeartVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] float m_LungVolume = 0.55f;
        [SerializeField, Range(0.5f, 10f)] float m_FadeSpeed = 4f;

        Instrument m_Instrument;
        IAuscultationSource m_Patient;
        bool m_Listening;

        public AudioSource heartSource { get => m_HeartSource; set => m_HeartSource = value; }
        public AudioSource lungSource { get => m_LungSource; set => m_LungSource = value; }
        public AudioClip defaultHeartClip { get => m_DefaultHeartClip; set => m_DefaultHeartClip = value; }
        public AudioClip defaultLungClip { get => m_DefaultLungClip; set => m_DefaultLungClip = value; }

        /// <summary>True while the chest piece is on a patient and the sounds are playing.</summary>
        public bool isListening => m_Listening;

        public string readingLabel => "Heart and lungs";

        public string readingValue
        {
            get
            {
                // Asked for at the moment of the snap, before Update has run, so look the patient up here too.
                var patient = m_Patient ?? FindPatient();
                return patient != null ? $"{patient.heartNote}; lungs {patient.lungNote}" : "heard";
            }
        }

        /// <summary>The patient whose chest socket currently holds the chest piece, or null.</summary>
        IAuscultationSource FindPatient()
        {
            if (m_Instrument == null) m_Instrument = GetComponent<Instrument>();
            var grab = m_Instrument != null ? m_Instrument.grabInteractable : null;
            if (grab == null) return null;
            var socket = grab.interactorsSelecting.OfType<InstrumentSocket>().FirstOrDefault();
            return socket != null ? socket.GetComponentInParent<IAuscultationSource>() : null;
        }

        void Awake()
        {
            m_Instrument = GetComponent<Instrument>();
            Prepare(m_HeartSource);
            Prepare(m_LungSource);
        }

        static void Prepare(AudioSource source)
        {
            if (source == null) return;
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f; // 2D: same in both ears
            source.volume = 0f;
        }

        void Update()
        {
            bool onPatient = m_Instrument != null && m_Instrument.isInSocket;
            if (onPatient && !m_Listening) Begin();
            else if (!onPatient && m_Listening) { m_Listening = false; m_Patient = null; }

            bool heard = m_Listening && UserIsBeside();
            Fade(m_HeartSource, heard ? m_HeartVolume : 0f);
            Fade(m_LungSource, heard ? m_LungVolume : 0f);
        }

        // The earpieces come off when the user walks away from the patient (see StethoscopeHeadset), and so does the sound.
        bool UserIsBeside()
        {
            var cam = Camera.main;
            return cam == null || Vector3.Distance(cam.transform.position, transform.position) < StethoscopeHeadset.TakeOffDistance;
        }

        void Begin()
        {
            m_Listening = true;
            m_Patient = FindPatient();

            Play(m_HeartSource, m_Patient?.heartClip != null ? m_Patient.heartClip : m_DefaultHeartClip);
            Play(m_LungSource, m_Patient?.lungClip != null ? m_Patient.lungClip : m_DefaultLungClip);
        }

        static void Play(AudioSource source, AudioClip clip)
        {
            if (source == null || clip == null) return;
            source.clip = clip;
            source.Play();
        }

        void Fade(AudioSource source, float target)
        {
            if (source == null) return;
            source.volume = Mathf.MoveTowards(source.volume, target, m_FadeSpeed * Time.deltaTime);
            if (!m_Listening && source.volume <= 0f && source.isPlaying) source.Stop();
        }
    }
}
