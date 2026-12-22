using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Rig
{
    /// <summary>
    /// Fades the view to black, with a short "step back" message, while the user's head is inside something
    /// solid (a wall, bed, patient or furniture). In VR nothing can stop a real step, so this is what keeps
    /// people from walking through things. It stays black on the far side of a wall as well, until the user
    /// is back where they came from. Lives on the Main Camera of the XR rig.
    /// Items that can be picked up, and the rig itself, never count as solid (same rules as ComfortRig).
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after ComfortRig has undone a teleport into something solid
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [AddComponentMenu("ER Responder/Head Fade")]
    public class HeadFade : MonoBehaviour
    {
        [Tooltip("Uses the ERResponder/HeadFade shader.")]
        [SerializeField] Material m_FadeMaterial;
        [Tooltip("The head counts as a ball of this radius (m).")]
        [SerializeField, Range(0.03f, 0.2f)] float m_HeadRadius = 0.09f;
        [SerializeField, Range(0.02f, 1f)] float m_FadeSeconds = 0.15f;
        [SerializeField, TextArea] string m_Message = "STEP BACK\nYou are inside something solid.";

        const float k_JumpMetres = 0.3f;   // more than this in one frame is a teleport or a recentre, not a step

        static readonly int k_Color = Shader.PropertyToID("_BaseColor");

        readonly Collider[] m_Hits = new Collider[24];
        readonly RaycastHit[] m_RayHits = new RaycastHit[24];
        Material m_Material, m_TextMaterial;
        Mesh m_Quad;
        MeshRenderer m_Overlay;
        Canvas m_Canvas;
        Vector3 m_LastFree, m_LastPosition;
        bool m_HaveLast;
        float m_Amount;

        public Material fadeMaterial { get => m_FadeMaterial; set => m_FadeMaterial = value; }

        /// <summary>True while the head is inside, or has passed through, something solid.</summary>
        public bool isBlocked { get; private set; }

        /// <summary>0 = clear view, 1 = black.</summary>
        public float amount => m_Amount;

        void Awake()
        {
            if (m_FadeMaterial == null) { Debug.LogWarning("[HeadFade] No fade material", this); enabled = false; return; }
            m_Material = new Material(m_FadeMaterial);

            // A quad that the shader stretches over the whole view; the large bounds keep it from being culled.
            m_Quad = new Mesh
            {
                name = "HeadFadeQuad",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
                bounds = new Bounds(Vector3.zero, Vector3.one * 100f),
            };
            var go = new GameObject("Head Fade", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = m_Quad;
            m_Overlay = go.GetComponent<MeshRenderer>();
            m_Overlay.sharedMaterial = m_Material;
            m_Overlay.shadowCastingMode = ShadowCastingMode.Off;
            m_Overlay.receiveShadows = false;
            m_Overlay.sortingOrder = 32000;
            BuildMessage();
            Show();
        }

        void BuildMessage()
        {
            var go = new GameObject("Head Fade Message", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 1.2f);
            go.transform.localScale = Vector3.one * 0.001f;
            m_Canvas = go.GetComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.overrideSorting = true;
            m_Canvas.sortingOrder = 32001;   // above the black
            ((RectTransform)go.transform).sizeDelta = new Vector2(1000f, 300f);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var r = (RectTransform)textGo.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 60;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = m_Message;
            // Drawn over whatever is closer than the message (the wall the head is in).
            m_TextMaterial = new Material(Canvas.GetDefaultCanvasMaterial());
            m_TextMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            text.material = m_TextMaterial;
        }

        void OnDestroy()
        {
            Destroy(m_Material);
            Destroy(m_TextMaterial);
            Destroy(m_Quad);
        }

        void LateUpdate()
        {
            Vector3 head = transform.position;
            bool inside = IsInside(head);
            if (!m_HaveLast || (head - m_LastPosition).sqrMagnitude > k_JumpMetres * k_JumpMetres)
            {
                // First frame, teleport or recentre: only where the head is now matters.
                m_HaveLast = true;
                m_LastFree = head;
                isBlocked = inside;
            }
            else
            {
                isBlocked = inside || IsBehindSolid(m_LastFree, head);
                if (!isBlocked) m_LastFree = head;
            }
            m_LastPosition = head;

            float target = isBlocked ? 1f : 0f;
            if (Mathf.Approximately(m_Amount, target)) return;
            // Unscaled: also works while the pause menu has stopped time.
            m_Amount = Mathf.MoveTowards(m_Amount, target, Time.unscaledDeltaTime / m_FadeSeconds);
            Show();
        }

        void Show()
        {
            m_Material.SetColor(k_Color, new Color(0f, 0f, 0f, m_Amount));
            m_Overlay.enabled = m_Amount > 0f;
            m_Canvas.enabled = m_Amount > 0.5f;
        }

        bool IsInside(Vector3 head)
        {
            int n = Physics.OverlapSphereNonAlloc(head, m_HeadRadius, m_Hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (IsSolid(m_Hits[i])) return true;
            return false;
        }

        bool IsBehindSolid(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return false;
            int n = Physics.RaycastNonAlloc(from, d / length, m_RayHits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (IsSolid(m_RayHits[i].collider)) return true;
            return false;
        }

        bool IsSolid(Collider c)
        {
            if (c == null || c.transform.IsChildOf(transform.root)) return false;
            var body = c.attachedRigidbody;
            if (body != null && !body.isKinematic) return false;                    // loose items
            return c.GetComponentInParent<XRGrabInteractable>() == null;            // held or socketed items
        }
    }
}
