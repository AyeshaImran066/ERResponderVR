using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.UI
{
    /// <summary>An instrument (or anything seated in a socket) that has a value to show in the bedside box.</summary>
    public interface IBedsideReadingProvider
    {
        string readingLabel { get; }
        string readingValue { get; }
    }

    /// <summary>
    /// The contextual box beside each bed: patient name, the current prompt, the readings
    /// taken so far and a short-lived warning line. Opaque background, placed about an
    /// arm's length from where the user stands.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ER Responder/Bedside UI Box")]
    public class BedsideUIBox : MonoBehaviour
    {
        [SerializeField] Text m_Title;
        [SerializeField] Text m_Prompt;
        [SerializeField] Text m_Readings;
        [SerializeField] Text m_Warning;
        [SerializeField] GameObject m_WarningPanel;
        [Tooltip("Turn the box about its vertical axis to face the user's head.")]
        [SerializeField] bool m_FaceUser = true;
        [SerializeField] string m_NoReadingsText = "No readings yet";

        readonly List<string> m_Labels = new List<string>();
        readonly Dictionary<string, string> m_Values = new Dictionary<string, string>();
        readonly StringBuilder m_Builder = new StringBuilder();
        float m_WarningUntil = -1f;
        Transform m_Head;
        Vector3 m_BaseScale, m_RestPosition, m_IntoWall;

        const float k_Size = 1.6f;             // the 0.40 x 0.30 m box was too small to read in the headset
        const float k_ReadingDistance = 1.3f;  // seen from further away it grows, up to k_MaxGrowth
        const float k_MaxGrowth = 1.45f;

        public Text titleText { get => m_Title; set => m_Title = value; }
        public Text promptText { get => m_Prompt; set => m_Prompt = value; }
        public Text readingsText { get => m_Readings; set => m_Readings = value; }
        public Text warningText { get => m_Warning; set => m_Warning = value; }
        public GameObject warningPanel { get => m_WarningPanel; set => m_WarningPanel = value; }

        /// <summary>Number of readings currently shown.</summary>
        public int readingCount => m_Labels.Count;

        void Awake()
        {
            if (m_WarningPanel != null) m_WarningPanel.SetActive(false);
            m_BaseScale = transform.localScale * k_Size;
            transform.localScale = m_BaseScale;
            m_RestPosition = transform.position;
            m_IntoWall = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            FitText(m_Prompt, 26);
            FitText(m_Readings, 26);
            FitText(m_Warning, 22);
            RenderReadings();
        }

        // Longer text gets a little smaller instead of being cut off.
        static void FitText(Text text, int smallest)
        {
            if (text == null) return;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = smallest;
            text.resizeTextForBestFit = true;
        }

        public void SetTitle(string title)
        {
            if (m_Title != null) m_Title.text = title;
        }

        public void SetPrompt(string prompt)
        {
            if (m_Prompt != null) m_Prompt.text = prompt;
        }

        /// <summary>Adds a reading or updates it in place; readings stay in the order they were first taken.</summary>
        public void SetReading(string label, string value)
        {
            if (string.IsNullOrEmpty(label)) return;
            if (!m_Values.ContainsKey(label)) m_Labels.Add(label);
            m_Values[label] = value;
            RenderReadings();
        }

        public void ClearReading(string label)
        {
            if (string.IsNullOrEmpty(label) || !m_Values.Remove(label)) return;
            m_Labels.Remove(label);
            RenderReadings();
        }

        public void ClearReadings()
        {
            m_Labels.Clear();
            m_Values.Clear();
            RenderReadings();
        }

        public bool TryGetReading(string label, out string value) => m_Values.TryGetValue(label, out value);

        /// <summary>Shows a red warning line for a few seconds (wrong instrument, wrong step).</summary>
        public void ShowWarning(string message, float seconds = 4f)
        {
            if (m_Warning != null) m_Warning.text = message;
            if (m_WarningPanel != null) m_WarningPanel.SetActive(true);
            m_WarningUntil = Time.time + Mathf.Max(0.5f, seconds);
        }

        void RenderReadings()
        {
            if (m_Readings == null) return;
            if (m_Labels.Count == 0) { m_Readings.text = m_NoReadingsText; return; }
            m_Builder.Length = 0;
            for (int i = 0; i < m_Labels.Count; i++)
            {
                if (i > 0) m_Builder.Append('\n');
                m_Builder.Append(m_Labels[i]).Append(":  ").Append(m_Values[m_Labels[i]]);
            }
            m_Readings.text = m_Builder.ToString();
        }

        void LateUpdate()
        {
            if (m_WarningUntil > 0f && Time.time >= m_WarningUntil)
            {
                m_WarningUntil = -1f;
                if (m_WarningPanel != null) m_WarningPanel.SetActive(false);
            }

            if (!m_FaceUser) return;
            if (m_Head == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                m_Head = cam.transform;
            }
            transform.localScale = m_BaseScale * Mathf.Clamp(Vector3.Distance(m_RestPosition, m_Head.position) / k_ReadingDistance, 1f, k_MaxGrowth);
            Vector3 away = m_RestPosition - m_Head.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0004f) return;
            away.Normalize();
            transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            // Come forward as it turns, or its far edge would sink into the wall behind it.
            float halfWidth = ((RectTransform)transform).rect.width * transform.localScale.x * 0.5f;
            transform.position = m_RestPosition - m_IntoWall * (halfWidth * Vector3.Cross(m_IntoWall, away).magnitude);
        }
    }
}
