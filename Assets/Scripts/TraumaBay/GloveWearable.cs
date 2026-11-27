using ERResponder.Instruments;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// The pair of gloves on the trolley. Reach for them and press grip: both virtual hands become
    /// gloved (<see cref="GlovedHands"/>), the pair disappears from the trolley and the hand gets a
    /// short haptic pulse. <see cref="Remove"/> takes the gloves off again and puts the pair back where
    /// it started; nothing in Week 2 calls it from the controllers, since the team's interaction design
    /// has no take-off gesture yet.
    /// Uses an XRSimpleInteractable (select only), so the gloves are never carried around.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRSimpleInteractable))]
    [AddComponentMenu("ER Responder/Trauma Bay/Glove Wearable")]
    public class GloveWearable : MonoBehaviour
    {
        [Tooltip("Material the hands get while gloved. Defaults to the gloves' own material.")]
        [SerializeField] Material m_GloveMaterial;
        [Tooltip("The hand must be this close to the gloves (metres) to put them on, so they cannot be put on with a far ray. 0 = any distance.")]
        [SerializeField, Range(0f, 2f)] float m_MaxReach = 0.45f;

        [Header("Audio (optional)")]
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioClip m_WearClip;

        [Header("Events")]
        public UnityEvent onWorn = new UnityEvent();
        public UnityEvent onRemoved = new UnityEvent();

        XRSimpleInteractable m_Interactable;
        Rigidbody m_Body;
        Renderer[] m_Renderers;
        Collider[] m_Colliders;
        Vector3 m_StartPos;
        Quaternion m_StartRot;
        bool m_WasKinematic;
        bool m_Worn;
        bool m_PendingWear;
        XRBaseInputInteractor m_PendingHand;
        IXRSelectInteractor m_PendingCancel;

        public bool isWorn => m_Worn;
        public Material gloveMaterial { get => m_GloveMaterial; set => m_GloveMaterial = value; }
        public float maxReach { get => m_MaxReach; set => m_MaxReach = Mathf.Max(0f, value); }
        public AudioSource audioSource { get => m_Audio; set => m_Audio = value; }
        public AudioClip wearClip { get => m_WearClip; set => m_WearClip = value; }

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Body = GetComponent<Rigidbody>();
            m_Renderers = GetComponentsInChildren<Renderer>(true);
            m_Colliders = GetComponentsInChildren<Collider>(true);
            if (m_GloveMaterial == null)
                foreach (var r in m_Renderers)
                    if (r != null && r.sharedMaterial != null) { m_GloveMaterial = r.sharedMaterial; break; }
        }

        void Start()
        {
            m_StartPos = transform.position;
            m_StartRot = transform.rotation;
        }

        void OnEnable()
        {
            if (m_Interactable != null) m_Interactable.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            if (m_Interactable != null) m_Interactable.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnDestroy()
        {
            // Leaving the Trauma Bay with gloves on: give the hands their skin back.
            if (m_Worn && GlovedHands.gloveMaterial == m_GloveMaterial) GlovedHands.Remove();
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (m_Worn || m_PendingWear) return;
            if (m_MaxReach > 0f && args.interactorObject != null &&
                Vector3.Distance(args.interactorObject.transform.position, ClosestPoint(args.interactorObject.transform.position)) > m_MaxReach)
            {
                // Too far (e.g. picked with the far ray): end this selection next frame so the gloves are not
                // left selected. The user just reaches closer and presses grip again.
                m_PendingCancel = args.interactorObject;
                return;
            }
            // Hide the gloves next frame, not inside XRI's select event.
            m_PendingWear = true;
            m_PendingHand = args.interactorObject as XRBaseInputInteractor;
        }

        /// <summary>Ends one interactor's selection of the gloves through the Interaction Manager (XRI's own exit path).</summary>
        void CancelSelection(IXRSelectInteractor interactor)
        {
            if (m_Interactable == null || !m_Interactable.isSelected || !m_Interactable.interactorsSelecting.Contains(interactor)) return;
            var manager = m_Interactable.interactionManager;
            if (manager != null) manager.SelectExit(interactor, m_Interactable);
            else
            {
                // No manager reference: disabling the interactable also ends its selections.
                m_Interactable.enabled = false;
                m_Interactable.enabled = true;
            }
        }

        void OnValidate() => m_MaxReach = Mathf.Max(0f, m_MaxReach);

        Vector3 ClosestPoint(Vector3 from)
        {
            Vector3 best = transform.position;
            float bestD = float.MaxValue;
            foreach (var c in m_Colliders)
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                var p = c.ClosestPoint(from);
                float d = (p - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        void Update()
        {
            if (m_PendingCancel != null)
            {
                CancelSelection(m_PendingCancel);
                m_PendingCancel = null;
            }
            if (!m_PendingWear) return;
            m_PendingWear = false;
            Wear(m_PendingHand);
            m_PendingHand = null;
        }

        /// <summary>Puts the gloves on both hands and hides the pair. Does nothing if they are already on.</summary>
        public void Wear(XRBaseInputInteractor hand = null)
        {
            if (m_Worn) return;
            if (m_GloveMaterial == null)
            {
                Debug.LogWarning("[GloveWearable] No glove material; the hands cannot change.", this);
                return;
            }
            m_Worn = true;
            int hands = GlovedHands.Wear(m_GloveMaterial);
            if (hands < 2) Debug.LogWarning($"[GloveWearable] Found {hands} virtual hand(s); expected 2.", this);

            SetPresent(false);
            if (m_Audio != null && m_WearClip != null) m_Audio.PlayOneShot(m_WearClip);
            InstrumentFeedback.Pulse(hand, 0.4f, 0.08f);
            onWorn.Invoke();
        }

        /// <summary>Takes the gloves off both hands and puts the pair back where it started.</summary>
        [ContextMenu("Remove Gloves")]
        public void Remove()
        {
            if (!m_Worn) return;
            m_Worn = false;
            GlovedHands.Remove();
            transform.SetPositionAndRotation(m_StartPos, m_StartRot);
            SetPresent(true);
            onRemoved.Invoke();
        }

        void SetPresent(bool present)
        {
            foreach (var r in m_Renderers) if (r != null) r.enabled = present;
            foreach (var c in m_Colliders) if (c != null) c.enabled = present;

            if (m_Body != null)
            {
                if (!present)
                {
                    m_WasKinematic = m_Body.isKinematic;
                    if (!m_Body.isKinematic) { m_Body.linearVelocity = Vector3.zero; m_Body.angularVelocity = Vector3.zero; }
                    m_Body.isKinematic = true;
                }
                else m_Body.isKinematic = m_WasKinematic;
            }
            // Disabling the interactable ends the current select cleanly and stops it being hovered while hidden.
            m_Interactable.enabled = present;
        }
    }
}
