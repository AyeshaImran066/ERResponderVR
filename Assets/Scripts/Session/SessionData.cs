using System;
using ERResponder.Core;
using ERResponder.Patients;
using ERResponder.TraumaBay;
using UnityEngine;

namespace ERResponder.Session
{
    /// <summary>
    /// Records one training session: when it started and ended, the Trauma Bay patient, the triage tags and
    /// pupil checks from the Triage Bay (Ayesha's <see cref="SessionEvents"/>) and the Trauma Bay procedure
    /// (<see cref="ProcedureEvents"/>). The data itself is a plain <see cref="SessionRecord"/>; this component
    /// only owns its lifecycle and listens to the events. Configuration comes from a <see cref="SessionSettings"/> asset.
    ///
    /// Lifecycle
    ///   - One per play session. It belongs in ER_Persistent (Systems), which stays loaded while the rooms load
    ///     additively. If no scene has one, <see cref="TraumaBayProcedure"/> creates it at start-up
    ///     (<see cref="EnsureInstance"/>), in the active scene, so it works before Ayesha adds it to ER_Persistent.
    ///   - The first one to wake up wins; any later copy logs a warning and removes itself, so additive loads or a
    ///     test scene never end up with two.
    ///   - Not DontDestroyOnLoad: the app never changes scene (rooms are additive), and the pause menu's Restart
    ///     reloads ER_Persistent on purpose, which must give a fresh session, not carry the old one over.
    ///   - The session ends when the procedure completes (once); <see cref="sessionEnded"/> then fires for the ending screen.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]   // awake before the scene objects that look it up
    [AddComponentMenu("ER Responder/Session Data")]
    public class SessionData : MonoBehaviour
    {
        [SerializeField] SessionSettings m_Settings;
        [Tooltip("Start recording as soon as this object wakes up (the normal case).")]
        [SerializeField] bool m_BeginOnAwake = true;

        static SessionData s_Instance;

        /// <summary>The session recorder in this play session, or null.</summary>
        public static SessionData instance => s_Instance;

        /// <summary>The current session's record, or null when there is no SessionData.</summary>
        public static SessionRecord current => s_Instance != null ? s_Instance.m_Record : null;

        /// <summary>A new session started recording.</summary>
        public static event Action<SessionRecord> sessionStarted;

        /// <summary>The session ended (the procedure is complete). Raised once per session, after the record is final.</summary>
        public static event Action<SessionRecord> sessionEnded;

        SessionRecord m_Record;

        public SessionSettings settings => m_Settings;
        public SessionRecord record => m_Record;
        public bool isRecording => m_Record != null && m_Record.hasStarted && !m_Record.hasEnded;

        /// <summary>
        /// Returns the SessionData, creating one (in the active scene) if there is none. A settings asset is only
        /// applied if the existing one has none yet.
        /// </summary>
        public static SessionData EnsureInstance(SessionSettings settings = null)
        {
            if (s_Instance == null)
            {
                var go = new GameObject("SessionData (created at runtime)");
                go.AddComponent<SessionData>();   // Awake runs here and makes it the instance
                Debug.Log("[SessionData] None in the open scenes; created one. Add a SessionData to ER_Persistent/Systems to configure it.", go);
            }
            if (s_Instance != null && s_Instance.m_Settings == null && settings != null) s_Instance.ApplySettings(settings);
            return s_Instance;
        }

        void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Debug.LogWarning($"[SessionData] Another SessionData ({s_Instance.name}) is already recording; removing this one.", this);
                Destroy(this);
                return;
            }
            s_Instance = this;
            m_Record = new SessionRecord();
            if (m_BeginOnAwake) BeginSession();
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
        }

        void OnEnable()
        {
            if (s_Instance != this) return;
            SessionEvents.triageTagged += OnTriageTagged;
            SessionEvents.triageCleared += OnTriageCleared;
            SessionEvents.pupilsChecked += OnPupilsChecked;
            ProcedureEvents.procedureStarted += OnProcedureStarted;
            ProcedureEvents.stepCompleted += OnStep;
            ProcedureEvents.wrongStep += OnWrongStep;
            ProcedureEvents.procedureCompleted += OnProcedureCompleted;
        }

        void OnDisable()
        {
            SessionEvents.triageTagged -= OnTriageTagged;
            SessionEvents.triageCleared -= OnTriageCleared;
            SessionEvents.pupilsChecked -= OnPupilsChecked;
            ProcedureEvents.procedureStarted -= OnProcedureStarted;
            ProcedureEvents.stepCompleted -= OnStep;
            ProcedureEvents.wrongStep -= OnWrongStep;
            ProcedureEvents.procedureCompleted -= OnProcedureCompleted;
        }

        /// <summary>Starts a fresh record (drops the current one). Called automatically on Awake.</summary>
        public void BeginSession()
        {
            m_Record = new SessionRecord();
            m_Record.Begin(m_Settings, Time.time);
            Debug.Log($"[SessionData] Session started: {m_Record.scenarioName}", this);
            sessionStarted?.Invoke(m_Record);
        }

        /// <summary>Counts the session time from now on. The start menu calls it when START is pressed.</summary>
        public void StartClock()
        {
            if (isRecording) m_Record.RestartClock(Time.time);
        }

        /// <summary>Ends the session now (normally done by procedure completion). Does nothing if it already ended.</summary>
        public void EndSession()
        {
            if (m_Record == null || m_Record.hasEnded) return;
            if (!m_Record.hasStarted) m_Record.Begin(m_Settings, Time.time);
            m_Record.End(Time.time);
            if (m_Settings == null || m_Settings.logSummary)
                Debug.Log("[SessionData] Session ended\n" + m_Record.BuildSummary(), this);
            sessionEnded?.Invoke(m_Record);
        }

        void ApplySettings(SessionSettings settings)
        {
            m_Settings = settings;
            if (m_Record != null && !m_Record.hasEnded) m_Record.ApplySettings(settings);
        }

        // ------------------------------------------------------------ event handlers

        bool Accepting => m_Record != null && !m_Record.hasEnded;

        void OnTriageTagged(PatientVitals patient, TriageCategory category)
        {
            if (Accepting) m_Record.SetTriage(patient, category, Time.time);
        }

        void OnTriageCleared(PatientVitals patient, TriageCategory previous)
        {
            if (Accepting) m_Record.ClearTriage(patient);
        }

        void OnPupilsChecked(PatientVitals patient, bool reactive)
        {
            if (Accepting) m_Record.AddPupilCheck(patient, reactive, Time.time);
        }

        void OnProcedureStarted(float time)
        {
            if (Accepting) m_Record.ProcedureStarted(time);
        }

        void OnStep(TraumaBayStep step, float time)
        {
            if (Accepting) m_Record.AddStep(step, time);
        }

        void OnWrongStep(string message)
        {
            if (Accepting) m_Record.AddWrongStep(message);
        }

        void OnProcedureCompleted(ProcedureResult result)
        {
            if (!Accepting) return;
            m_Record.ProcedureCompleted(result);
            EndSession();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            sessionStarted = null;
            sessionEnded = null;
        }
    }
}
