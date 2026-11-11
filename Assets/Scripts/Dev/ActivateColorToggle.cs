using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ERResponder.Dev
{
    /// <summary>Test helper for the DevSandbox: pulling the trigger while holding the object toggles its colour.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ActivateColorToggle : MonoBehaviour
    {
        [SerializeField] Color m_ActiveColor = new Color(0.2f, 0.8f, 0.3f);

        Renderer m_Renderer;
        MaterialPropertyBlock m_Block;
        Color m_Original = Color.white;
        bool m_On;

        void Awake()
        {
            m_Renderer = GetComponentInChildren<Renderer>();
            m_Block = new MaterialPropertyBlock();
            var mat = m_Renderer != null ? m_Renderer.sharedMaterial : null;
            if (mat != null && mat.HasProperty("_BaseColor")) m_Original = mat.GetColor("_BaseColor");
            GetComponent<XRGrabInteractable>().activated.AddListener(OnActivated);
        }

        void OnActivated(ActivateEventArgs args)
        {
            m_On = !m_On;
            if (m_Renderer == null) return;
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetColor("_BaseColor", m_On ? m_ActiveColor : m_Original);
            m_Renderer.SetPropertyBlock(m_Block);
        }
    }
}
