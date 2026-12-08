using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ERResponder.Session
{
    /// <summary>
    /// Saves every finished session for the user test: one JSON file with the full SessionRecord, and
    /// one row appended to a CSV with the numbers the test sheet asks for (times, wrong steps, triage
    /// accuracy). Files go to Application.persistentDataPath/SessionLogs (the path is logged).
    /// Put it next to SessionData in ER_Persistent/Systems.
    /// </summary>
    [AddComponentMenu("ER Responder/Session Log Writer")]
    public class SessionLogWriter : MonoBehaviour
    {
        [Tooltip("Optional participant code typed in before a test run, e.g. T03. No names.")]
        [SerializeField] string m_ParticipantCode = "";

        public string participantCode { get => m_ParticipantCode; set => m_ParticipantCode = value; }

        /// <summary>Folder the logs are written to.</summary>
        public static string folder => Path.Combine(Application.persistentDataPath, "SessionLogs");

        /// <summary>Path of the last JSON file written (for tests).</summary>
        public string lastJsonPath { get; private set; }

        void OnEnable() => SessionData.sessionEnded += OnSessionEnded;
        void OnDisable() => SessionData.sessionEnded -= OnSessionEnded;

        void OnSessionEnded(SessionRecord record)
        {
            if (record == null) return;
            try
            {
                Directory.CreateDirectory(folder);
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string code = string.IsNullOrWhiteSpace(m_ParticipantCode) ? "anon" : Sanitize(m_ParticipantCode);
                lastJsonPath = Path.Combine(folder, $"session_{stamp}_{code}.json");
                File.WriteAllText(lastJsonPath, JsonUtility.ToJson(record, true));

                string csv = Path.Combine(folder, "sessions.csv");
                bool header = !File.Exists(csv);
                using (var w = new StreamWriter(csv, append: true))
                {
                    if (header)
                        w.WriteLine("ended_at,participant,session_s,procedure_s,procedure_status,triage_tagged,triage_correct," +
                                    "triage_changes,pupil_checks,gloves,gloves_before_cleaning,wrong_steps");
                    int correct = record.triage.Count(t => t.isCorrect);
                    w.WriteLine(string.Join(",",
                        record.endedAt, code,
                        F(record.sessionSeconds),
                        record.isProcedureComplete ? F(record.procedureSeconds) : "",
                        record.procedureStatus, record.triage.Count, correct, record.triageChanges,
                        record.pupilChecks.Count, record.glovesWorn, record.glovesBeforeCleaning, record.wrongSteps));
                }
                Debug.Log($"[SessionLog] Saved {lastJsonPath} and a row in {csv}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SessionLog] Could not save the session log: {e.Message}");
            }
        }

        static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

        static string Sanitize(string s) => new string(s.Where(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_').ToArray());
    }
}
