using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.Instruments
{
    /// <summary>Supplies the blood pressure the cuff should read for a given patient.</summary>
    public interface IBloodPressureSource
    {
        int systolicMmHg { get; }
        int diastolicMmHg { get; }
    }

    /// <summary>
    /// Manual aneroid sphygmomanometer.
    ///
    /// The user wraps the cuff on the patient's upper arm, then squeezes the bulb with the
    /// trigger. Each squeeze inflates the cuff and drives the gauge needle up. When the user
    /// stops squeezing the cuff bleeds down on its own; the systolic value is taken as the
    /// needle passes it and the diastolic as it passes that, after which the reading is final.
    /// Pumping before the cuff is on the arm raises <see cref="onWrongStep"/> instead.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/BP Machine")]
    public class BPMachine : MonoBehaviour
    {
        public enum Phase { Idle, Inflating, Deflating, Complete }

        const float k_SocketAboveArm = 0.04f;   // the upper-arm socket sits this far above the middle of the arm

        [System.Serializable] public class FloatEvent : UnityEvent<float> { }
        [System.Serializable] public class ReadingEvent : UnityEvent<int, int> { }
        [System.Serializable] public class MessageEvent : UnityEvent<string> { }

        [Header("Parts")]
        [Tooltip("The cuff. It must be seated in an upper-arm socket before the bulb does anything.")]
        [SerializeField] Instrument m_Cuff;
        [Tooltip("Needle on the gauge face. Rotated about its local Z axis.")]
        [SerializeField] Transform m_Needle;
        [Tooltip("Bulb mesh, squashed briefly on every pump.")]
        [SerializeField] Transform m_BulbVisual;

        [Header("Gauge")]
        [SerializeField] float m_MaxMmHg = 300f;
        [Tooltip("Needle angle at 0 mmHg, in degrees about local Z.")]
        [SerializeField] float m_NeedleZeroAngle = 0f;
        [Tooltip("Degrees swept between 0 and the maximum. Negative sweeps clockwise.")]
        [SerializeField] float m_NeedleSweepAngle = -320f;
        [SerializeField] float m_NeedleSmoothing = 14f;

        [Header("Pumping")]
        [SerializeField, Range(5f, 60f)] float m_MmHgPerPump = 22f;
        [Tooltip("How fast the cuff bleeds down while the needle is being read.")]
        [SerializeField, Range(1f, 20f)] float m_BleedMmHgPerSecond = 12f;
        [Tooltip("Seconds without a pump before the cuff is treated as deflating.")]
        [SerializeField, Range(0.2f, 3f)] float m_PumpIdleTime = 0.8f;
        [SerializeField, Range(0.3f, 1f)] float m_BulbSqueezeScale = 0.72f;
        [SerializeField, Range(1f, 20f)] float m_BulbRecoverSpeed = 7f;

        [Header("Reading")]
        [Tooltip("The cuff must be taken this far above systolic before a reading counts.")]
        [SerializeField] float m_RequiredHeadroomMmHg = 20f;
        [Tooltip("Used when no IBloodPressureSource is attached to the patient.")]
        [SerializeField] int m_FallbackSystolic = 122;
        [SerializeField] int m_FallbackDiastolic = 78;

        [Header("Audio (optional)")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_PumpClip;
        [SerializeField] AudioClip m_ReadingClip;

        [Header("Events")]
        public FloatEvent onPressureChanged = new FloatEvent();
        public UnityEvent onPumped = new UnityEvent();
        public ReadingEvent onReadingComplete = new ReadingEvent();
        public MessageEvent onWrongStep = new MessageEvent();

        float m_Pressure;
        float m_PeakPressure;
        float m_LastPumpTime = -99f;
        float m_BulbScaleFactor = 1f;
        Vector3 m_BulbRestScale = Vector3.one;
        bool m_SystolicPassed;
        Phase m_Phase = Phase.Idle;
        IBloodPressureSource m_Source;

        /// <summary>What the user is told to pump past. High enough for every patient, so it gives nothing away.</summary>
        public const int PumpTarget = 200;

        /// <summary>Current cuff pressure in mmHg.</summary>
        public float pressureMmHg => m_Pressure;

        /// <summary>Where the measurement has got to.</summary>
        public Phase phase => m_Phase;

        /// <summary>Last completed reading, or (0, 0) if there isn't one yet.</summary>
        public Vector2Int lastReading { get; private set; }

        public Instrument cuff { get => m_Cuff; set => m_Cuff = value; }
        public Transform needle { get => m_Needle; set => m_Needle = value; }
        public Transform bulbVisual { get => m_BulbVisual; set => m_BulbVisual = value; }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip pumpClip { get => m_PumpClip; set => m_PumpClip = value; }
        public AudioClip readingClip { get => m_ReadingClip; set => m_ReadingClip = value; }

        int targetSystolic => m_Source?.systolicMmHg ?? m_FallbackSystolic;
        int targetDiastolic => m_Source?.diastolicMmHg ?? m_FallbackDiastolic;

        /// <summary>True when the cuff is seated in a socket on the patient.</summary>
        public bool cuffOnArm => m_Cuff != null && m_Cuff.isInSocket;

        void Awake()
        {
            if (m_BulbVisual != null) m_BulbRestScale = m_BulbVisual.localScale;
            if (m_Audio == null) m_Audio = GetComponent<AudioSource>();
            WrapRoundArm();
            if (GetComponent<BPTubes>() == null) gameObject.AddComponent<BPTubes>();
            if (GetComponent<CuffReadout>() == null) gameObject.AddComponent<CuffReadout>();
        }

        // The cuff is modelled open along its X axis, but the arm lies along the patient's Z axis, so it used to snap on
        // sideways. This is the point and direction of the cuff that a socket lines up with; hands do not use it.
        void WrapRoundArm()
        {
            var grab = m_Cuff != null ? m_Cuff.grabInteractable : null;
            if (grab == null || grab.attachTransform != null) return;
            var attach = new GameObject("Arm Attach").transform;
            attach.SetParent(m_Cuff.transform, false);
            attach.localPosition = new Vector3(0f, k_SocketAboveArm, 0f);
            attach.localRotation = Quaternion.Euler(0f, 90f, 0f);
            grab.attachTransform = attach;
        }

        /// <summary>Point the cuff at a patient's vitals. Pass null to fall back to the inspector values.</summary>
        public void SetPatient(IBloodPressureSource source) => m_Source = source;

        /// <summary>One squeeze of the bulb. Called by <see cref="BPBulb"/> on every trigger press.</summary>
        public void Pump()
        {
            if (!cuffOnArm)
            {
                onWrongStep.Invoke("Wrap the cuff around the patient's upper arm first.");
                return;
            }

            if (m_Phase == Phase.Complete) ResetReading();

            m_Pressure = Mathf.Min(m_Pressure + m_MmHgPerPump, m_MaxMmHg);
            m_PeakPressure = Mathf.Max(m_PeakPressure, m_Pressure);
            m_LastPumpTime = Time.time;
            m_Phase = Phase.Inflating;
            m_BulbScaleFactor = m_BulbSqueezeScale;

            onPumped.Invoke();
            onPressureChanged.Invoke(m_Pressure);
            if (m_Audio != null && m_PumpClip != null) m_Audio.PlayOneShot(m_PumpClip);
        }

        /// <summary>Clears the current measurement so the cuff can be used again.</summary>
        public void ResetReading()
        {
            m_Pressure = 0f;
            m_PeakPressure = 0f;
            m_SystolicPassed = false;
            m_Phase = Phase.Idle;
            onPressureChanged.Invoke(m_Pressure);
        }

        void Update()
        {
            StepBulb();

            // Taking the cuff off part-way through abandons the measurement.
            if (!cuffOnArm && m_Phase != Phase.Idle && m_Phase != Phase.Complete)
            {
                ResetReading();
                return;
            }

            if (m_Phase == Phase.Inflating && Time.time - m_LastPumpTime > m_PumpIdleTime)
                m_Phase = Phase.Deflating;

            if (m_Phase == Phase.Deflating || m_Phase == Phase.Complete)
                Bleed();

            StepNeedle();
        }

        void Bleed()
        {
            if (m_Pressure <= 0f) return;

            float before = m_Pressure;
            m_Pressure = Mathf.Max(0f, m_Pressure - m_BleedMmHgPerSecond * Time.deltaTime);
            if (!Mathf.Approximately(before, m_Pressure)) onPressureChanged.Invoke(m_Pressure);

            if (m_Phase != Phase.Deflating) return;

            // A reading only counts if the cuff was taken clear above the systolic value first.
            bool inflatedEnough = m_PeakPressure >= targetSystolic + m_RequiredHeadroomMmHg;

            if (!m_SystolicPassed && inflatedEnough && m_Pressure <= targetSystolic)
                m_SystolicPassed = true;

            if (m_SystolicPassed && m_Pressure <= targetDiastolic)
                CompleteReading();
            else if (!inflatedEnough && m_Pressure <= 0f)
            {
                m_PeakPressure = 0f;
                m_Phase = Phase.Idle;
                onPressureChanged.Invoke(0f);
                onWrongStep.Invoke($"Not pumped high enough. Squeeze the bulb past {PumpTarget} and try again.");
            }
        }

        void CompleteReading()
        {
            m_Phase = Phase.Complete;
            lastReading = new Vector2Int(targetSystolic, targetDiastolic);
            onReadingComplete.Invoke(lastReading.x, lastReading.y);
            if (m_Audio != null && m_ReadingClip != null) m_Audio.PlayOneShot(m_ReadingClip);
        }

        void StepBulb()
        {
            if (m_BulbVisual == null) return;
            m_BulbScaleFactor = Mathf.MoveTowards(m_BulbScaleFactor, 1f, m_BulbRecoverSpeed * Time.deltaTime);
            m_BulbVisual.localScale = m_BulbRestScale * m_BulbScaleFactor;
        }

        void StepNeedle()
        {
            if (m_Needle == null || m_MaxMmHg <= 0f) return;
            float target = m_NeedleZeroAngle + m_NeedleSweepAngle * Mathf.Clamp01(m_Pressure / m_MaxMmHg);
            float current = m_Needle.localEulerAngles.z;
            float z = Mathf.LerpAngle(current, target, 1f - Mathf.Exp(-m_NeedleSmoothing * Time.deltaTime));
            var e = m_Needle.localEulerAngles;
            m_Needle.localEulerAngles = new Vector3(e.x, e.y, z);
        }
    }
}
