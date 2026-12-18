using System.Linq;
using System.Text;
using ERResponder.Session;
using ERResponder.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ERResponder.Comfort
{
    /// <summary>
    /// A small opaque panel on the left controller. Raise the hand and look at it to see which step
    /// comes next and the triage rules (which tag colour goes with which vitals). It only shows while
    /// it is being looked at, so it never sits in the user's view.
    /// </summary>
    [DisallowMultipleComponent]
    public class WristGuide : MonoBehaviour
    {
        const float k_Scale = 0.0007f;          // metres per canvas unit
        const float k_Width = 420f, k_Height = 330f;

        Canvas m_Canvas;
        Text m_Title, m_Body;
        Transform m_Head;
        TutorialStation m_Tutorial;
        string m_LastText;

        public static void EnsureOnLeftController()
        {
            if (FindAnyObjectByType<WristGuide>() != null) return;
            var left = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Left Controller" && t.gameObject.scene.IsValid());
            if (left == null) return;
            new GameObject("Wrist Guide").AddComponent<WristGuide>().transform.SetParent(left, false);
        }

        void Awake()
        {
            // Canvas faces the head when the controller's top side is turned toward the face.
            transform.localPosition = new Vector3(0f, 0.09f, 0.02f);
            transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            transform.localScale = Vector3.one * k_Scale;

            m_Canvas = gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(k_Width, k_Height);

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(transform, false);
            var bgRt = (RectTransform)bgGo.transform;
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.07f, 0.10f, 0.14f, 1f);

            m_Title = MakeText("Title", 30, FontStyle.Bold, new Color(1f, 0.85f, 0.2f), new Vector2(12f, -10f), new Vector2(k_Width - 24f, 80f));
            m_Body = MakeText("Body", 22, FontStyle.Normal, Color.white, new Vector2(12f, -92f), new Vector2(k_Width - 24f, k_Height - 100f));
            m_Canvas.enabled = false;
        }

        Text MakeText(string name, int size, FontStyle style, Color colour, Vector2 topLeft, Vector2 extent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = topLeft;
            r.sizeDelta = extent;
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.fontStyle = style; t.color = colour;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        void LateUpdate()
        {
            if (m_Head == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                m_Head = cam.transform;
            }
            Vector3 toPanel = transform.position - m_Head.position;
            float dist = toPanel.magnitude;
            bool looking = dist < 0.8f && dist > 0.05f &&
                           Vector3.Dot(m_Head.forward, toPanel / dist) > 0.8f &&
                           Vector3.Dot(transform.forward, toPanel / dist) > 0.3f;
            m_Canvas.enabled = looking;
            if (!looking) return;

            if (m_Tutorial == null) m_Tutorial = FindAnyObjectByType<TutorialStation>();
            Compose(m_Tutorial, out string title, out string body);
            string both = title + "\n" + body;
            if (both == m_LastText) return;
            m_LastText = both;
            m_Title.text = title;
            m_Body.text = body;
        }

        const string k_Guide =
            "TRIAGE GUIDE (tag on the LEFT WRIST)\n" +
            "<color=#ff5a4d>RED</color>: SpO2 under 90, or breathing under 10 or over 28, or pupils fixed, or BP over 160 or under 90\n" +
            "<color=#ffd23d>YELLOW</color>: pulse over 100 or SpO2 under 97, but not red\n" +
            "<color=#5fe07a>GREEN</color>: everything normal";

        internal static void Compose(TutorialStation tutorial, out string title, out string body)
        {
            var rec = SessionData.current;
            var sb = new StringBuilder();

            if (tutorial != null && !tutorial.isComplete)
            {
                title = "STEP 1 of 6: Practice";
                sb.Append("Find the orange block on the stand in front of you. Point at it and hold GRIP (side button) to pick it up. Pull TRIGGER to use it. Let go of GRIP to put it down.");
            }
            else if (rec == null)
            {
                title = "ER Responder";
                sb.Append("Go to the patients in the Triage Bay and check each one.");
            }
            else if (rec.pupilChecks.Count < 2)
            {
                title = "STEP 2 of 6: Pupils";
                sb.Append("Take the penlight from the trolley and shine it into the eyes of Patient 1 and Patient 2.\n");
                sb.Append($"Checked: {rec.pupilChecks.Count} of 2");
            }
            else if (rec.triage.Count < 4)
            {
                title = $"STEP 3 of 6: Readings and tags ({rec.triage.Count}/4)";
                sb.Append("For each patient clip on the oximeter, stethoscope and BP cuff. The box on the wall shows the readings. Then take a tag from the rack and put it on the patient's left wrist.\n\n");
                sb.Append(k_Guide);
            }
            else if (rec.procedureStatus == ProcedureStatus.NotStarted)
            {
                title = "STEP 4 of 6: Trauma Bay";
                sb.Append("All patients are tagged. Go through the door and follow the blue line to the Trauma Bay. Push a thumbstick forward to aim, let go to teleport.");
            }
            else if (rec.procedureStatus == ProcedureStatus.InProgress)
            {
                title = "STEP 5 of 6: Clean and dress";
                sb.Append("Put on gloves. Pick up the forceps and squeeze the TRIGGER to grab a cotton ball. Dip it in the pyodine bowl, dab the wound, drop the used cotton in the yellow bin, then place the bandage on the wound.");
            }
            else
            {
                title = "STEP 6 of 6: Done";
                sb.Append("The wound is dressed. Read your summary on the ending screen.");
            }
            body = sb.ToString();
        }
    }
}
