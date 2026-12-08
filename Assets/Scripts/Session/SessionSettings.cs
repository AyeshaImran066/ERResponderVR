using ERResponder.Patients;
using UnityEngine;

namespace ERResponder.Session
{
    /// <summary>
    /// Static, reusable configuration for a training session (what the scenario is and who the Trauma Bay
    /// patient is). It never holds results: those live in a <see cref="SessionRecord"/> created fresh for
    /// every session by <see cref="SessionData"/>. One asset in Assets/Data/Session, built by Sana's builder;
    /// create more with Assets > Create > ER Responder > Session Settings.
    /// </summary>
    [CreateAssetMenu(menuName = "ER Responder/Session Settings", fileName = "SessionSettings")]
    public class SessionSettings : ScriptableObject
    {
        [Tooltip("Shown on the ending screen and in the log.")]
        public string scenarioName = "Trauma Bay: clean and dress a wound";

        [Tooltip("The patient treated in the Trauma Bay (one of Ayesha's profiles in Assets/Data/Patients). " +
                 "Empty: the ending screen says the patient is not set.")]
        public PatientVitalsProfile traumaPatient;

        [Header("Ending screen")]
        [Tooltip("Show the completion screen when the dressing is applied.")]
        public bool showEndScreen = true;
        [Tooltip("How far in front of the user's head the ending screen appears (metres).")]
        [Range(0.6f, 2.5f)] public float endScreenDistance = 1.1f;

        [Header("Log")]
        [Tooltip("Write the session summary to the Console when the session ends.")]
        public bool logSummary = true;
    }
}
