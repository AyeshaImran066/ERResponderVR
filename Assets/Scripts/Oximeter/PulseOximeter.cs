using System.Linq;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Fingertip pulse oximeter. Clipped onto a patient's fingertip socket it measures for a moment,
    /// then shows that patient's SpO2 and pulse on its own screen, blinks the pulse marker once per
    /// beat, and turns the SpO2 orange when it is low. It also feeds the bedside UI box.
    /// The patient's values come from an IOximetrySource on the patient (see PatientOximetry).
    /// </summary>
    [RequireComponent(typeof(Instrument))]
    [AddComponentMenu("ER Responder/Pulse Oximeter")]
    public class PulseOximeter : MonoBehaviour, IBedsideReadingProvider
    {
        [System.Serializable] public class ReadingEvent : UnityEvent<int, int> { }

        [Header("Screen")]
        [SerializeField] Text m_SpO2Text;
        [SerializeField] Text m_PulseText;
        [SerializeField] Graphic m_PulseMarker;

        [Header("Behaviour")]
        [Tooltip("Seconds after clipping on before the numbers appear, as on a real oximeter.")]
        [SerializeField, Range(0f, 5f)] float m_MeasureSeconds = 2f;
        [Tooltip("SpO2 below this is shown in the low colour.")]
        [SerializeField, Range(80, 100)] int m_LowSpO2Threshold = 92;
        [SerializeField] Color m_IdleColor = new Color(0.45f, 0.52f, 0.56f);
        [SerializeField] Color m_NormalColor = new Color(0.35f, 0.95f, 0.55f);
        [SerializeField] Color m_LowColor = new Color(1.00f, 0.55f, 0.15f);

        [Header("Used when the patient has no IOximetrySource")]
        [SerializeField] int m_FallbackSpO2 = 98;
        [SerializeField] int m_FallbackPulse = 76;

        [Header("Events")]
        [Tooltip("Fires once per clip-on, when the numbers first appear: SpO2, pulse. For logging.")]
        public ReadingEvent onReadingShown = new ReadingEvent();

        Instrument m_Instrument;
        IOximetrySource m_Patient;
        bool m_OnFinger;
        bool m_Announced;
        float m_ReadyTime;
        float m_BeatPhase;

        // Last values written to the screen, so text is only rebuilt when something changes.
        int m_ShownSpO2 = int.MinValue, m_ShownPulse = int.MinValue, m_ShownDots = -1;

        public Text spo2Text { get => m_SpO2Text; set => m_SpO2Text = value; }
        public Text pulseText { get => m_PulseText; set => m_PulseText = value; }
        public Graphic pulseMarker { get => m_PulseMarker; set => m_PulseMarker = value; }
        public float measureSeconds { get => m_MeasureSeconds; set => m_MeasureSeconds = Mathf.Max(0f, value); }

        /// <summary>True while the oximeter is clipped onto a patient.</summary>
        public bool isOnFinger => m_OnFinger;

        /// <summary>True once the measuring delay is over and the numbers are on screen.</summary>
        public bool isReading => m_OnFinger && Time.time >= m_ReadyTime;

        public int spo2Percent
        {
            get
            {
                var p = m_Patient ?? FindPatient();
                return p != null ? Mathf.Clamp(p.spo2Percent, 0, 100) : m_FallbackSpO2;
            }
        }

        public int pulseBpm
        {
            get
            {
                var p = m_Patient ?? FindPatient();
                return p != null ? Mathf.Max(0, p.pulseBpm) : m_FallbackPulse;
            }
        }

        // IBedsideReadingProvider. Asked for at the moment of the snap, so it looks the patient up itself.
        public string readingLabel => "SpO2 / pulse";   // same label the bedside box already uses
        public string readingValue => $"{spo2Percent} %  /  {pulseBpm} bpm";

        void Awake()
        {
            m_Instrument = GetComponent<Instrument>();
            if (GetComponent<OximeterScreen>() == null) gameObject.AddComponent<OximeterScreen>();   // keeps the numbers upright
        }

        void OnEnable()
        {
            var grab = m_Instrument != null ? m_Instrument.grabInteractable : null;
            if (grab == null) return;
            grab.selectEntered.AddListener(OnSelectEntered);
            grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            var grab = m_Instrument != null ? m_Instrument.grabInteractable : null;
            if (grab == null) return;
            grab.selectEntered.RemoveListener(OnSelectEntered);
            grab.selectExited.RemoveListener(OnSelectExited);
        }

        void Start() => ShowIdle();

        /// <summary>The patient whose socket currently holds the oximeter, or null.</summary>
        IOximetrySource FindPatient()
        {
            if (m_Instrument == null) m_Instrument = GetComponent<Instrument>();
            var grab = m_Instrument != null ? m_Instrument.grabInteractable : null;
            if (grab == null) return null;
            var socket = grab.interactorsSelecting.OfType<InstrumentSocket>().FirstOrDefault();
            return socket != null ? socket.GetComponentInParent<IOximetrySource>() : null;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (!(args.interactorObject is InstrumentSocket socket)) return; // picked up by a hand
            m_OnFinger = true;
            m_Announced = false;
            m_Patient = socket.GetComponentInParent<IOximetrySource>();
            m_ReadyTime = Time.time + m_MeasureSeconds;
            m_BeatPhase = 0f;
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (!(args.interactorObject is InstrumentSocket)) return;
            m_OnFinger = false;
            m_Patient = null;
            ShowIdle();
        }

        void Update()
        {
            if (!m_OnFinger) return;

            if (Time.time < m_ReadyTime)
            {
                int dots = 1 + (int)(Time.time * 3f) % 3; // "." ".." "..." while measuring
                if (dots != m_ShownDots)
                {
                    m_ShownDots = dots;
                    string s = new string('.', dots);
                    SetText(m_SpO2Text, s, m_IdleColor);
                    SetText(m_PulseText, s, m_IdleColor);
                    m_ShownSpO2 = m_ShownPulse = int.MinValue;
                }
                SetMarker(false);
                return;
            }

            int spo2 = spo2Percent;
            int pulse = pulseBpm;
            if (spo2 != m_ShownSpO2 || pulse != m_ShownPulse)
            {
                m_ShownSpO2 = spo2;
                m_ShownPulse = pulse;
                m_ShownDots = -1;
                SetText(m_SpO2Text, spo2.ToString(), spo2 < m_LowSpO2Threshold ? m_LowColor : m_NormalColor);
                SetText(m_PulseText, pulse.ToString(), m_NormalColor);
            }

            if (!m_Announced)
            {
                m_Announced = true;
                onReadingShown.Invoke(spo2, pulse);
            }

            // Blink the marker briefly once per heartbeat.
            if (pulse > 0)
            {
                m_BeatPhase += Time.deltaTime * pulse / 60f;
                if (m_BeatPhase >= 1f) m_BeatPhase -= Mathf.Floor(m_BeatPhase);
                SetMarker(m_BeatPhase < 0.2f);
            }
            else SetMarker(false);
        }

        void ShowIdle()
        {
            m_ShownSpO2 = m_ShownPulse = int.MinValue;
            m_ShownDots = -1;
            SetText(m_SpO2Text, "--", m_IdleColor);
            SetText(m_PulseText, "--", m_IdleColor);
            SetMarker(false);
        }

        static void SetText(Text t, string value, Color color)
        {
            if (t == null) return;
            t.text = value;
            t.color = color;
        }

        void SetMarker(bool on)
        {
            if (m_PulseMarker != null && m_PulseMarker.enabled != on) m_PulseMarker.enabled = on;
        }
    }
}
