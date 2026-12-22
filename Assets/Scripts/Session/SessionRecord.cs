using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ERResponder.Patients;
using ERResponder.TraumaBay;
using UnityEngine;

namespace ERResponder.Session
{
    public enum ProcedureStatus { NotStarted = 0, InProgress = 1, Completed = 2 }

    /// <summary>A patient's vitals at the moment they were recorded (copied from the profile, so later edits do not change the record).</summary>
    [Serializable]
    public struct VitalsSnapshot
    {
        public int spo2Percent;
        public int pulseBpm;
        public int systolic;
        public int diastolic;
        public PupilState pupils;

        public static VitalsSnapshot From(PatientVitalsProfile p) => p == null ? default : new VitalsSnapshot
        {
            spo2Percent = p.spo2Percent, pulseBpm = p.pulseBpm, systolic = p.systolic, diastolic = p.diastolic, pupils = p.pupils,
        };

        public static VitalsSnapshot From(PatientVitals p) => p == null ? default : new VitalsSnapshot
        {
            spo2Percent = p.spo2Percent, pulseBpm = p.pulseBpm, systolic = p.systolicMmHg, diastolic = p.diastolicMmHg, pupils = p.pupilState,
        };

        public override string ToString() =>
            $"SpO2 {spo2Percent}%, pulse {pulseBpm} bpm, BP {systolic}/{diastolic}, pupils {(pupils == PupilState.Reactive ? "reactive" : "fixed and dilated")}";
    }

    /// <summary>The tag currently on one patient (the latest one; an earlier tag that was replaced or removed is only counted).</summary>
    [Serializable]
    public class TriageEntry
    {
        public string patientId;
        public string displayName;
        public TriageCategory category;
        public TriageCategory expected;
        public float time;
        public VitalsSnapshot vitals;

        public bool isCorrect => expected != TriageCategory.None && category == expected;
    }

    [Serializable]
    public struct PupilCheckEntry
    {
        public string patientId;
        public bool reactive;
        public float time;
    }

    [Serializable]
    public struct StepEntry
    {
        public TraumaBayStep step;
        public float time;
    }

    /// <summary>
    /// Everything recorded during one session. Plain data (no Unity object references), created fresh by
    /// <see cref="SessionData"/> for every session, so it can be read by the ending screen, logged or saved
    /// as JSON (<c>JsonUtility.ToJson</c>). Times are <c>Time.time</c> seconds (they stop while paused);
    /// the wall-clock start and end are also kept, as ISO 8601 strings.
    /// </summary>
    [Serializable]
    public class SessionRecord
    {
        const int k_MaxMessages = 20;

        [Header("Session")]
        public string scenarioName;
        public string startedAt;      // local wall-clock time, ISO 8601
        public string endedAt;
        public float startTime = -1f;
        public float endTime = -1f;

        [Header("Trauma Bay patient (from SessionSettings)")]
        public string patientId;
        public string patientName;
        public string patientPresentation;
        public TriageCategory patientExpectedTriage;
        public VitalsSnapshot patientVitals;

        [Header("Triage Bay")]
        public List<TriageEntry> triage = new List<TriageEntry>();
        public int triageChanges;
        public List<PupilCheckEntry> pupilChecks = new List<PupilCheckEntry>();

        [Header("Trauma Bay procedure")]
        public ProcedureStatus procedureStatus = ProcedureStatus.NotStarted;
        public float procedureStartTime = -1f;
        public float procedureEndTime = -1f;
        public List<StepEntry> steps = new List<StepEntry>();
        public bool glovesWorn;
        public bool glovesBeforeCleaning;
        public int cottonSoaked;
        public int dabs;
        public int cottonDisposed;
        public int usedCottonDisposed;
        public int wrongSteps;
        public List<string> wrongStepMessages = new List<string>();

        [Header("Settings used")]
        public bool showEndScreen = true;

        public bool hasStarted => startTime >= 0f;
        public bool hasEnded => endTime >= 0f;
        public bool isProcedureComplete => procedureStatus == ProcedureStatus.Completed;

        /// <summary>Seconds since the session started (frozen once it has ended).</summary>
        public float sessionSeconds => !hasStarted ? 0f : Mathf.Max(0f, (hasEnded ? endTime : Time.time) - startTime);

        /// <summary>Seconds from the first Trauma Bay action to the dressing (or so far, while in progress).</summary>
        public float procedureSeconds
        {
            get
            {
                if (procedureStartTime < 0f) return 0f;
                float end = procedureEndTime >= 0f ? procedureEndTime : Time.time;
                return Mathf.Max(0f, end - procedureStartTime);
            }
        }

        public int correctTriageCount
        {
            get { int n = 0; foreach (var t in triage) if (t.isCorrect) n++; return n; }
        }

        // ------------------------------------------------------------ writing (SessionData only)

        internal void Begin(SessionSettings settings, float time)
        {
            startTime = time;
            startedAt = DateTime.Now.ToString("s", CultureInfo.InvariantCulture);
            ApplySettings(settings);
        }

        internal void RestartClock(float time)
        {
            startTime = time;
            startedAt = DateTime.Now.ToString("s", CultureInfo.InvariantCulture);
        }

        internal void ApplySettings(SessionSettings settings)
        {
            scenarioName = settings != null ? settings.scenarioName : "ER Responder session";
            showEndScreen = settings == null || settings.showEndScreen;
            var p = settings != null ? settings.traumaPatient : null;
            patientId = p != null ? p.patientId : string.Empty;
            patientName = p != null ? p.displayName : string.Empty;
            patientPresentation = p != null ? p.presentation : string.Empty;
            patientExpectedTriage = p != null ? p.expectedTriage : TriageCategory.None;
            patientVitals = VitalsSnapshot.From(p);
        }

        internal void End(float time)
        {
            if (hasEnded) return;
            endTime = time;
            endedAt = DateTime.Now.ToString("s", CultureInfo.InvariantCulture);
        }

        internal void SetTriage(PatientVitals patient, TriageCategory category, float time)
        {
            if (patient == null) return;
            var entry = FindTriage(patient.patientId);
            if (entry == null)
            {
                entry = new TriageEntry { patientId = patient.patientId };
                triage.Add(entry);
            }
            else triageChanges++;
            entry.displayName = patient.displayName;
            entry.category = category;
            entry.expected = patient.expectedTriage;
            entry.time = time;
            entry.vitals = VitalsSnapshot.From(patient);
        }

        internal void ClearTriage(PatientVitals patient)
        {
            if (patient == null) return;
            var entry = FindTriage(patient.patientId);
            if (entry == null) return;
            triage.Remove(entry);
            triageChanges++;
        }

        internal void AddPupilCheck(PatientVitals patient, bool reactive, float time) =>
            pupilChecks.Add(new PupilCheckEntry { patientId = patient != null ? patient.patientId : "?", reactive = reactive, time = time });

        internal void ProcedureStarted(float time)
        {
            if (procedureStatus != ProcedureStatus.NotStarted) return;
            procedureStatus = ProcedureStatus.InProgress;
            procedureStartTime = time;
        }

        internal void AddStep(TraumaBayStep step, float time)
        {
            foreach (var s in steps) if (s.step == step) return;   // each step once
            steps.Add(new StepEntry { step = step, time = time });
        }

        internal void AddWrongStep(string message)
        {
            wrongSteps++;
            if (!string.IsNullOrEmpty(message) && wrongStepMessages.Count < k_MaxMessages) wrongStepMessages.Add(message);
        }

        /// <summary>Copies the procedure's own totals (they are authoritative) and marks it complete.</summary>
        internal void ProcedureCompleted(ProcedureResult r)
        {
            if (procedureStartTime < 0f || r.startTime < procedureStartTime) procedureStartTime = r.startTime;
            procedureEndTime = r.endTime;
            procedureStatus = ProcedureStatus.Completed;
            glovesWorn = r.glovesWorn;
            glovesBeforeCleaning = r.glovesBeforeCleaning;
            cottonSoaked = r.cottonSoaked;
            dabs = r.dabs;
            cottonDisposed = r.cottonDisposed;
            usedCottonDisposed = r.usedCottonDisposed;
            wrongSteps = Mathf.Max(wrongSteps, r.wrongSteps);
        }

        TriageEntry FindTriage(string id)
        {
            foreach (var t in triage) if (t.patientId == id) return t;
            return null;
        }

        // ------------------------------------------------------------ reading

        /// <summary>"1 min 05 s" / "42 s".</summary>
        public static string FormatDuration(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return s >= 60 ? $"{s / 60} min {s % 60:00} s" : $"{s} s";
        }

        public string statusText
        {
            get
            {
                switch (procedureStatus)
                {
                    case ProcedureStatus.Completed: return "Completed: wound cleaned and dressed";
                    case ProcedureStatus.InProgress: return "In progress";
                    default: return "Not started";
                }
            }
        }

        /// <summary>The body of the ending screen and the Console summary: short lines, most important first.</summary>
        public string BuildSummary()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Procedure: {statusText}");
            sb.AppendLine($"Procedure time: {FormatDuration(procedureSeconds)}");
            sb.AppendLine($"Session time: {FormatDuration(sessionSeconds)}");

            if (!string.IsNullOrEmpty(patientId))
                sb.AppendLine($"Patient: {patientName} ({patientId}), {patientVitals}");
            else
                sb.AppendLine("Patient: not set (choose one in SessionSettings)");

            sb.AppendLine($"Gloves: {(glovesWorn ? (glovesBeforeCleaning ? "worn before cleaning" : "worn, but after cleaning started") : "not worn")}");
            sb.AppendLine($"Used cotton in clinical waste: {usedCottonDisposed} of {dabs}");
            sb.AppendLine($"Wrong steps: {wrongSteps}");

            if (triage.Count > 0)
            {
                sb.Append($"Triage tags ({correctTriageCount} of {triage.Count} correct): ");
                for (int i = 0; i < triage.Count; i++)
                {
                    var t = triage[i];
                    if (i > 0) sb.Append(", ");
                    sb.Append($"{t.patientId} {t.category}{(t.isCorrect ? "" : $" (expected {t.expected})")}");
                }
                sb.AppendLine();
            }
            else sb.AppendLine("Triage tags: none recorded");

            return sb.ToString().TrimEnd();
        }
    }
}
