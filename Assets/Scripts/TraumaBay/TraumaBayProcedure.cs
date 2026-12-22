using System.Collections.Generic;
using ERResponder.Session;
using UnityEngine;
using UnityEngine.Events;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// The Trauma Bay procedure as a whole: gloves on -> clamp cotton -> soak it in pyodine -> clean the wound ->
    /// throw the used cotton in the clinical waste -> apply the dressing. It only listens to the interaction
    /// components' own events (it adds no physics or interaction of its own), keeps the totals, and raises
    /// <see cref="ProcedureEvents"/> for SessionData. It completes exactly once, when the dressing goes on;
    /// the dressing socket itself stays off until the wound is cleaned, so completion can never come first.
    ///
    /// Only "clean before dressing" is enforced. Gloves and disposing of the cotton are recorded (and shown on the
    /// ending screen) but do not block the dressing, so a dropped ball can never leave the user stuck.
    ///
    /// References are set by Sana's scene builder; any left empty are looked up in this object's own scene.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Trauma Bay/Trauma Bay Procedure")]
    public class TraumaBayProcedure : MonoBehaviour
    {
        [SerializeField] WoundSite m_Wound;
        [SerializeField] WoundDressing m_Dressing;
        [SerializeField] GloveWearable m_Gloves;
        [SerializeField] List<ForcepsClamp> m_Forceps = new List<ForcepsClamp>();
        [SerializeField] List<PyodineDipZone> m_DipZones = new List<PyodineDipZone>();
        [SerializeField] List<ClinicalWasteZone> m_WasteZones = new List<ClinicalWasteZone>();

        [Header("Session")]
        [Tooltip("Scenario and patient for SessionData. Applied only if the SessionData has no settings of its own.")]
        [SerializeField] SessionSettings m_Settings;

        [Header("Events")]
        public UnityEvent onStarted = new UnityEvent();
        public UnityEvent onCompleted = new UnityEvent();

        ProcedureResult m_Result;
        ProcedureStatus m_Status = ProcedureStatus.NotStarted;
        readonly HashSet<TraumaBayStep> m_Done = new HashSet<TraumaBayStep>();
        bool m_Subscribed;
        bool m_GloveWarned, m_CottonWarned;

        const string k_GlovesFirst = "Put on the gloves before you touch the cotton or the wound.";
        const string k_BinFirst = "Drop the used cotton ball in the yellow bin before you place the bandage.";
        const string k_NowDispose = "The wound is clean. Now drop the used cotton in the yellow bin, then place the bandage.";
        const float k_MessageSeconds = 7f;

        public ProcedureStatus status => m_Status;
        public bool isComplete => m_Status == ProcedureStatus.Completed;
        public ProcedureResult result => m_Result;
        public bool HasDone(TraumaBayStep step) => m_Done.Contains(step);

        public WoundSite wound { get => m_Wound; set => m_Wound = value; }
        public WoundDressing dressing { get => m_Dressing; set => m_Dressing = value; }
        public GloveWearable gloves { get => m_Gloves; set => m_Gloves = value; }
        public List<ForcepsClamp> forceps => m_Forceps;
        public List<PyodineDipZone> dipZones => m_DipZones;
        public List<ClinicalWasteZone> wasteZones => m_WasteZones;
        public SessionSettings settings { get => m_Settings; set => m_Settings = value; }

        void Awake()
        {
            FindMissingReferences();
            if (m_Wound == null) Debug.LogWarning("[TraumaBayProcedure] No WoundSite; the procedure cannot complete.", this);
            if (m_Dressing == null) Debug.LogWarning("[TraumaBayProcedure] No WoundDressing; the dressing cannot be applied, so the procedure cannot complete.", this);
            if (m_Forceps.Count == 0) Debug.LogWarning("[TraumaBayProcedure] No ForcepsClamp found; clamping cotton will not start the procedure timer.", this);
            if (m_WasteZones.Count == 0) Debug.LogWarning("[TraumaBayProcedure] No ClinicalWasteZone found; cotton disposal will not be recorded.", this);
            if (m_Settings == null) Debug.LogWarning("[TraumaBayProcedure] No SessionSettings; the session will have no patient or scenario name.", this);
        }

        // After every Awake in the scene, so a SessionData placed in the same scene is found rather than duplicated.
        void Start() => SessionData.EnsureInstance(m_Settings);

        void OnEnable() => Subscribe(true);
        void OnDisable() => Subscribe(false);

        void FindMissingReferences()
        {
            var scene = gameObject.scene;
            if (m_Wound == null) m_Wound = FindInScene<WoundSite>(scene);
            if (m_Dressing == null) m_Dressing = FindInScene<WoundDressing>(scene);
            if (m_Gloves == null) m_Gloves = FindInScene<GloveWearable>(scene);
            m_Forceps.RemoveAll(x => x == null);
            m_DipZones.RemoveAll(x => x == null);
            m_WasteZones.RemoveAll(x => x == null);
            if (m_Forceps.Count == 0) m_Forceps.AddRange(FindAllInScene<ForcepsClamp>(scene));
            if (m_DipZones.Count == 0) m_DipZones.AddRange(FindAllInScene<PyodineDipZone>(scene));
            if (m_WasteZones.Count == 0) m_WasteZones.AddRange(FindAllInScene<ClinicalWasteZone>(scene));
        }

        static T FindInScene<T>(UnityEngine.SceneManagement.Scene scene) where T : Component
        {
            foreach (var c in FindAllInScene<T>(scene)) return c;
            return null;
        }

        static List<T> FindAllInScene<T>(UnityEngine.SceneManagement.Scene scene) where T : Component
        {
            var list = new List<T>();
            foreach (var c in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.gameObject.scene == scene) list.Add(c);
            return list;
        }

        void Subscribe(bool on)
        {
            if (on == m_Subscribed) return;
            m_Subscribed = on;
            if (m_Gloves != null)
            {
                if (on) m_Gloves.onWorn.AddListener(OnGlovesOn); else m_Gloves.onWorn.RemoveListener(OnGlovesOn);
            }
            foreach (var f in m_Forceps)
            {
                if (f == null) continue;
                if (on) f.onClamped.AddListener(OnClamped); else f.onClamped.RemoveListener(OnClamped);
            }
            foreach (var d in m_DipZones)
            {
                if (d == null) continue;
                if (on) d.onSoaked.AddListener(OnSoaked); else d.onSoaked.RemoveListener(OnSoaked);
            }
            if (m_Wound != null)
            {
                if (on)
                {
                    m_Wound.onDabbed.AddListener(OnDabbed);
                    m_Wound.onCleaned.AddListener(OnCleaned);
                    m_Wound.onWrongStep.AddListener(OnWrongStep);
                }
                else
                {
                    m_Wound.onDabbed.RemoveListener(OnDabbed);
                    m_Wound.onCleaned.RemoveListener(OnCleaned);
                    m_Wound.onWrongStep.RemoveListener(OnWrongStep);
                }
            }
            foreach (var w in m_WasteZones)
            {
                if (w == null) continue;
                if (on) w.onDisposed.AddListener(OnDisposed); else w.onDisposed.RemoveListener(OnDisposed);
            }
            if (m_Dressing != null)
            {
                if (on)
                {
                    m_Dressing.onApplied.AddListener(OnDressingApplied);
                    m_Dressing.onWrongStep.AddListener(OnWrongStep);
                }
                else
                {
                    m_Dressing.onApplied.RemoveListener(OnDressingApplied);
                    m_Dressing.onWrongStep.RemoveListener(OnWrongStep);
                }
            }
        }

        // ------------------------------------------------------------ handlers

        void OnGlovesOn()
        {
            if (isComplete) return;
            Begin();
            m_Result.glovesWorn = true;
            Step(TraumaBayStep.GlovesOn);
        }

        void OnClamped(CottonBall cotton)
        {
            if (isComplete) return;
            Begin();
            Step(TraumaBayStep.CottonClamped);
            if (!GlovedHands.areGloved) WarnOnce(ref m_GloveWarned, k_GlovesFirst);
        }

        void OnSoaked(CottonBall cotton)
        {
            if (isComplete) return;
            Begin();
            m_Result.cottonSoaked++;
            Step(TraumaBayStep.CottonSoaked);
        }

        void OnDabbed(CottonBall cotton)
        {
            if (isComplete) return;
            Begin();
            m_Result.dabs++;
        }

        void OnCleaned()
        {
            if (isComplete) return;
            Begin();
            m_Result.glovesBeforeCleaning = GlovedHands.areGloved;
            Step(TraumaBayStep.WoundCleaned);
            StepPanelLink.ShowGood(k_NowDispose, k_MessageSeconds);
        }

        void OnDisposed(CottonBall cotton)
        {
            if (cotton == null) return;
            bool used = cotton.isUsed;
            m_Result.cottonDisposed++;
            if (used) m_Result.usedCottonDisposed++;
            ProcedureEvents.RaiseCottonDisposed(used);
            if (used && !isComplete) Step(TraumaBayStep.CottonDisposed);
        }

        void OnWrongStep(string message)
        {
            if (isComplete) return;
            m_Result.wrongSteps++;
            ProcedureEvents.RaiseWrongStep(message);
        }

        void OnDressingApplied(BandageDressing bandage) => Complete();

        // Reminders for steps that are recorded but not enforced: said once, and counted as a wrong step.
        void WarnOnce(ref bool warned, string message)
        {
            if (warned) return;
            warned = true;
            OnWrongStep(message);
            StepPanelLink.Show(message, k_MessageSeconds);
        }

        void Update()
        {
            if (m_CottonWarned || isComplete || m_Wound == null || !m_Wound.isCleaned || m_Dressing == null) return;
            if (m_Result.usedCottonDisposed == 0 && m_Dressing.isBandageInHandNearby) WarnOnce(ref m_CottonWarned, k_BinFirst);
        }

        // ------------------------------------------------------------ state

        void Begin()
        {
            if (m_Status != ProcedureStatus.NotStarted) return;
            m_Status = ProcedureStatus.InProgress;
            m_Result.startTime = Time.time;
            ProcedureEvents.RaiseStarted(m_Result.startTime);
            onStarted.Invoke();
        }

        void Step(TraumaBayStep step)
        {
            if (!m_Done.Add(step)) return;   // each step is reported once
            ProcedureEvents.RaiseStep(step, Time.time);
        }

        /// <summary>
        /// Completes the procedure once. Ignored unless the wound is cleaned (the dressing socket already guarantees
        /// that; this is the second guard). Normally called by the dressing being applied.
        /// </summary>
        public void Complete()
        {
            if (isComplete) return;
            if (m_Wound == null || !m_Wound.isCleaned)
            {
                Debug.LogWarning("[TraumaBayProcedure] Completion ignored: the wound is not cleaned.", this);
                return;
            }
            Begin();
            Step(TraumaBayStep.DressingApplied);
            m_Status = ProcedureStatus.Completed;
            m_Result.endTime = Time.time;
            ProcedureEvents.RaiseCompleted(m_Result);
            onCompleted.Invoke();
        }
    }
}
