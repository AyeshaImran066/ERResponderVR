using UnityEngine;

namespace ERResponder.Instruments
{
    /// <summary>
    /// SpO2 and pulse for one patient, read by the pulse oximeter. Put it on the patient root.
    /// A simple stand-in until the shared per-patient vitals data exists: that data can implement
    /// IOximetrySource itself and this component can then be removed.
    /// </summary>
    [AddComponentMenu("ER Responder/Patient Oximetry")]
    public class PatientOximetry : MonoBehaviour, IOximetrySource
    {
        [SerializeField, Range(50, 100)] int m_SpO2 = 98;
        [SerializeField, Range(20, 220)] int m_Pulse = 76;

        public int spo2Percent { get => m_SpO2; set => m_SpO2 = Mathf.Clamp(value, 0, 100); }
        public int pulseBpm { get => m_Pulse; set => m_Pulse = Mathf.Max(0, value); }
    }
}
