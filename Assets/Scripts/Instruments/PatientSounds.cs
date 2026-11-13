using UnityEngine;

namespace ERResponder.Instruments
{
    /// <summary>What a stethoscope hears on a given patient.</summary>
    public interface IAuscultationSource
    {
        AudioClip heartClip { get; }
        AudioClip lungClip { get; }
        /// <summary>Short finding for the bedside box, e.g. "72 bpm, regular".</summary>
        string heartNote { get; }
        string lungNote { get; }
    }

    /// <summary>
    /// Heart and lung sounds for one patient. Put it on the patient root; the stethoscope
    /// looks it up from the chest socket it is placed on.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Patient Sounds")]
    public class PatientSounds : MonoBehaviour, IAuscultationSource
    {
        [SerializeField] AudioClip m_HeartClip;
        [SerializeField] AudioClip m_LungClip;
        [SerializeField] string m_HeartNote = "72 bpm, regular";
        [SerializeField] string m_LungNote = "clear";

        public AudioClip heartClip { get => m_HeartClip; set => m_HeartClip = value; }
        public AudioClip lungClip { get => m_LungClip; set => m_LungClip = value; }
        public string heartNote { get => m_HeartNote; set => m_HeartNote = value; }
        public string lungNote { get => m_LungNote; set => m_LungNote = value; }
    }
}
