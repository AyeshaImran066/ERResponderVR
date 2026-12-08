using System;
using UnityEngine;

namespace ERResponder.TraumaBay
{
    /// <summary>The Trauma Bay steps, in the order the procedure expects them. Recorded once each (the first time).</summary>
    public enum TraumaBayStep
    {
        GlovesOn = 0,
        CottonClamped = 1,
        CottonSoaked = 2,
        WoundCleaned = 3,
        CottonDisposed = 4,
        DressingApplied = 5,
    }

    /// <summary>What <see cref="ProcedureEvents.procedureCompleted"/> reports. Times are <c>Time.time</c> (they stop while paused).</summary>
    [Serializable]
    public struct ProcedureResult
    {
        public float startTime;
        public float endTime;
        public bool glovesWorn;
        public bool glovesBeforeCleaning;
        public int cottonSoaked;
        public int dabs;
        public int cottonDisposed;
        public int usedCottonDisposed;
        public int wrongSteps;

        /// <summary>Seconds from the first Trauma Bay action to the dressing going on.</summary>
        public float elapsedSeconds => Mathf.Max(0f, endTime - startTime);
    }

    /// <summary>
    /// Trauma Bay procedure events, raised only by <see cref="TraumaBayProcedure"/>. SessionData listens to them
    /// the same way it listens to Ayesha's <c>ERResponder.Core.SessionEvents</c> (subscribe in OnEnable,
    /// unsubscribe in OnDisable). Kept separate from SessionEvents so that shared file is not changed.
    /// </summary>
    public static class ProcedureEvents
    {
        /// <summary>The first Trauma Bay action happened (gloves on or a cotton ball clamped). Argument: Time.time.</summary>
        public static event Action<float> procedureStarted;

        /// <summary>A step happened for the first time. Arguments: the step and Time.time.</summary>
        public static event Action<TraumaBayStep, float> stepCompleted;

        /// <summary>A wrong step (dry or used cotton on the wound, dressing before cleaning). Argument: the message shown.</summary>
        public static event Action<string> wrongStep;

        /// <summary>A cotton ball went into the clinical waste. Argument: true if it was a used one.</summary>
        public static event Action<bool> cottonDisposed;

        /// <summary>The dressing is on a clean wound. Raised exactly once per procedure.</summary>
        public static event Action<ProcedureResult> procedureCompleted;

        internal static void RaiseStarted(float time)
        {
            Debug.Log($"[TraumaBay] Procedure started at {time:0.0} s");
            procedureStarted?.Invoke(time);
        }

        internal static void RaiseStep(TraumaBayStep step, float time)
        {
            Debug.Log($"[TraumaBay] Step {step} at {time:0.0} s");
            stepCompleted?.Invoke(step, time);
        }

        internal static void RaiseWrongStep(string message)
        {
            Debug.Log($"[TraumaBay] Wrong step: {message}");
            wrongStep?.Invoke(message);
        }

        internal static void RaiseCottonDisposed(bool used) => cottonDisposed?.Invoke(used);

        internal static void RaiseCompleted(ProcedureResult result)
        {
            Debug.Log($"[TraumaBay] Procedure complete in {result.elapsedSeconds:0.0} s ({result.wrongSteps} wrong step(s))");
            procedureCompleted?.Invoke(result);
        }

        // Clear listeners when entering play mode with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            procedureStarted = null;
            stepCompleted = null;
            wrongStep = null;
            cottonDisposed = null;
            procedureCompleted = null;
        }
    }
}
