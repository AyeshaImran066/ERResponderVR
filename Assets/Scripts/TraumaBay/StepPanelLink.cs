using ERResponder.Comfort;
using UnityEngine;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// Shows Trauma Bay messages on the team's floating step panel (<see cref="StepHud"/>), so there is only ever one
    /// panel in front of the user, and lets the Trauma Bay take its own message down early.
    /// </summary>
    static class StepPanelLink
    {
        static float s_ShownUntil;

        /// <summary>Shows a red warning for some seconds (real time).</summary>
        public static void Show(string message, float seconds)
        {
            StepHud.Toast(message, seconds);
            s_ShownUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Shows a green message: a step went well, and what comes next.</summary>
        public static void ShowGood(string message, float seconds)
        {
            StepHud.Info(message, seconds);
            s_ShownUntil = 0f;   // not a warning, so Hide leaves it alone
        }

        /// <summary>Takes our warning down early; does nothing if it has already gone.</summary>
        public static void Hide()
        {
            if (Time.unscaledTime >= s_ShownUntil) return;
            s_ShownUntil = 0f;
            StepHud.Toast(string.Empty, 0f);   // a message that ends now
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_ShownUntil = 0f;
    }
}
