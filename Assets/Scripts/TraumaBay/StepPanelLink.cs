using System;
using System.Reflection;
using UnityEngine;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// Shows a Trauma Bay message on the team's floating step panel (Musab's <c>ERResponder.Comfort.StepHud</c>),
    /// so there is only ever one panel in front of the user. StepHud is looked up by name because it arrives with
    /// feature/musab-comfort-guidance: the Trauma Bay compiles with or without it, and messages appear as soon as
    /// it is in the project. Once it is on main this can become a plain <c>StepHud.Toast(...)</c> call.
    /// </summary>
    static class StepPanelLink
    {
        const string k_PanelType = "ERResponder.Comfort.StepHud";

        static bool s_Resolved;
        static Action<string, float> s_Toast;
        static float s_ShownUntil;

        /// <summary>Shows <paramref name="message"/> for some seconds (real time). False if the panel is not in the project.</summary>
        public static bool Show(string message, float seconds)
        {
            if (!Resolve()) return false;
            s_Toast(message, seconds);
            s_ShownUntil = Time.unscaledTime + seconds;
            return true;
        }

        /// <summary>Takes our message down early; does nothing if it has already gone.</summary>
        public static void Hide()
        {
            if (s_Toast == null || Time.unscaledTime >= s_ShownUntil) return;
            s_ShownUntil = 0f;
            s_Toast(string.Empty, 0f);   // a message that ends now
        }

        static bool Resolve()
        {
            if (s_Resolved) return s_Toast != null;
            s_Resolved = true;
            var toast = typeof(StepPanelLink).Assembly.GetType(k_PanelType)?.GetMethod("Toast",
                BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(float) }, null);
            if (toast != null) s_Toast = (Action<string, float>)Delegate.CreateDelegate(typeof(Action<string, float>), toast);
            else Debug.LogWarning($"[StepPanelLink] {k_PanelType}.Toast not found; Trauma Bay messages are not shown on screen.");
            return s_Toast != null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Resolved = false;
            s_Toast = null;
            s_ShownUntil = 0f;
        }
    }
}
