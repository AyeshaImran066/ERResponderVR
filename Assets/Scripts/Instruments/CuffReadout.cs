using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.Instruments
{
    /// <summary>
    /// Makes the pressure readable while the cuff is on an arm: the dial grows and turns to face the user, and a small
    /// panel above it shows the number and what to do next. Added by <see cref="BPMachine"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class CuffReadout : MonoBehaviour
    {
        const float k_DialScale = 1.5f;
        static readonly Vector3 k_DialOnArm = new Vector3(0f, 0.115f, 0f);

        BPMachine m_Machine;
        Transform m_Gauge;
        Vector3 m_GaugePos, m_GaugeScale;
        Quaternion m_GaugeRot;
        Canvas m_Canvas;
        Text m_Number, m_Hint;
        bool m_OnArm;

        void Start()
        {
            m_Machine = GetComponent<BPMachine>();
            if (m_Machine == null || m_Machine.needle == null || m_Machine.needle.parent == null) { enabled = false; return; }
            m_Gauge = m_Machine.needle.parent;
            m_GaugePos = m_Gauge.localPosition; m_GaugeRot = m_Gauge.localRotation; m_GaugeScale = m_Gauge.localScale;
            BuildPanel();
        }

        void OnDestroy() { if (m_Canvas != null) Destroy(m_Canvas.gameObject); }

        void LateUpdate()
        {
            bool onArm = m_Machine.cuffOnArm;
            var cam = Camera.main;
            if (onArm != m_OnArm)
            {
                m_OnArm = onArm;
                m_Gauge.localPosition = onArm ? k_DialOnArm : m_GaugePos;
                m_Gauge.localScale = onArm ? m_GaugeScale * k_DialScale : m_GaugeScale;
                m_Gauge.localRotation = m_GaugeRot;
            }
            m_Canvas.enabled = onArm && cam != null;
            if (!onArm || cam == null) return;

            // The dial's face is on its -Z side.
            Vector3 eye = cam.transform.position;
            m_Gauge.rotation = Quaternion.LookRotation(m_Gauge.position - eye, Vector3.up);
            var t = m_Canvas.transform;
            t.position = m_Gauge.position + Vector3.up * 0.13f;
            t.rotation = Quaternion.LookRotation(t.position - eye, Vector3.up);
            t.localScale = Vector3.one * 0.0005f * Mathf.Clamp(Vector3.Distance(t.position, eye), 0.8f, 2f);

            int now = Mathf.RoundToInt(m_Machine.pressureMmHg);
            switch (m_Machine.phase)
            {
                case BPMachine.Phase.Complete:
                    Show($"{m_Machine.lastReading.x} / {m_Machine.lastReading.y}", "Blood pressure measured");
                    break;
                case BPMachine.Phase.Deflating:
                    Show($"{now} mmHg", "Wait: the pressure is falling");
                    break;
                case BPMachine.Phase.Inflating:
                    Show($"{now} mmHg", now >= BPMachine.PumpTarget ? "High enough. Stop squeezing" : $"Keep squeezing, past {BPMachine.PumpTarget}");
                    break;
                default:
                    Show("0 mmHg", "Hold the bulb, squeeze TRIGGER");
                    break;
            }
        }

        void Show(string number, string hint)
        {
            if (m_Number.text != number) m_Number.text = number;
            if (m_Hint.text != hint) m_Hint.text = hint;
        }

        void BuildPanel()
        {
            var go = new GameObject("BP Readout", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            m_Canvas = go.GetComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            ((RectTransform)go.transform).sizeDelta = new Vector2(560f, 170f);
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            Stretch(bg, go.transform, 0f, 1f);
            bg.GetComponent<Image>().color = new Color(0.07f, 0.10f, 0.14f, 1f);
            m_Number = Label("Number", go.transform, 0.40f, 1f, 76, FontStyle.Bold, Color.white);
            m_Hint = Label("Hint", go.transform, 0f, 0.42f, 34, FontStyle.Normal, new Color(1f, 0.85f, 0.2f));
            m_Canvas.enabled = false;
        }

        static void Stretch(GameObject go, Transform parent, float bottom, float top)
        {
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = new Vector2(0f, bottom); r.anchorMax = new Vector2(1f, top);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static Text Label(string name, Transform parent, float bottom, float top, int size, FontStyle style, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            Stretch(go, parent, bottom, top);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.fontStyle = style; t.color = colour; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
