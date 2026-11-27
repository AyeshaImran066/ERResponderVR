using System;
using ERResponder.Patients;
using UnityEngine;

namespace ERResponder.Core
{
    /// <summary>
    /// Events that SessionData records. Gameplay code raises them; SessionData (Sana) subscribes
    /// in OnEnable and unsubscribes in OnDisable. Nothing here stores data itself.
    ///
    /// <code>
    /// void OnEnable()  { SessionEvents.triageTagged += OnTriage; }
    /// void OnDisable() { SessionEvents.triageTagged -= OnTriage; }
    /// void OnTriage(PatientVitals p, TriageCategory c) { /* store p.patientId, c, Time.time */ }
    /// </code>
    /// </summary>
    public static class SessionEvents
    {
        /// <summary>A triage tag snapped onto a patient's wrist.</summary>
        public static event Action<PatientVitals, TriageCategory> triageTagged;

        /// <summary>A triage tag was taken off a patient's wrist (the previous colour is passed).</summary>
        public static event Action<PatientVitals, TriageCategory> triageCleared;

        /// <summary>The penlight was held on a patient's eyes long enough to judge them. True if the pupils reacted.</summary>
        public static event Action<PatientVitals, bool> pupilsChecked;

        public static void RaiseTriageTagged(PatientVitals patient, TriageCategory category)
        {
            Debug.Log($"[Session] {Name(patient)} tagged {category}");
            triageTagged?.Invoke(patient, category);
        }

        public static void RaiseTriageCleared(PatientVitals patient, TriageCategory previous)
        {
            Debug.Log($"[Session] {Name(patient)} tag {previous} removed");
            triageCleared?.Invoke(patient, previous);
        }

        public static void RaisePupilsChecked(PatientVitals patient, bool reactive)
        {
            Debug.Log($"[Session] {Name(patient)} pupils checked: {(reactive ? "reactive" : "fixed and dilated")}");
            pupilsChecked?.Invoke(patient, reactive);
        }

        static string Name(PatientVitals p) => p != null ? p.patientId : "unknown patient";

        // Clear listeners when entering play mode with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            triageTagged = null;
            triageCleared = null;
            pupilsChecked = null;
        }
    }
}
