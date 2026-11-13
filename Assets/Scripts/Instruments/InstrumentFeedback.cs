using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Haptic cues shared by the instruments: one short pulse for a correct action,
    /// a double buzz for a wrong one. Safe to call with a null hand (nothing happens).
    /// </summary>
    public static class InstrumentFeedback
    {
        public static void Pulse(XRBaseInputInteractor hand, float amplitude = 0.5f, float duration = 0.08f)
        {
            if (hand != null) hand.SendHapticImpulse(Mathf.Clamp01(amplitude), duration);
        }

        /// <summary>Two buzzes in a row. <paramref name="host"/> runs the timing and must be active.</summary>
        public static void DoubleBuzz(MonoBehaviour host, XRBaseInputInteractor hand)
        {
            if (host == null || hand == null || !host.isActiveAndEnabled) return;
            host.StartCoroutine(DoubleBuzzRoutine(hand));
        }

        static IEnumerator DoubleBuzzRoutine(XRBaseInputInteractor hand)
        {
            hand.SendHapticImpulse(0.9f, 0.09f);
            yield return new WaitForSeconds(0.17f);
            if (hand != null) hand.SendHapticImpulse(0.9f, 0.09f);
        }
    }
}
