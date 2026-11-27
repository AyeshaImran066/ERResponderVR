using System.Collections.Generic;
using UnityEngine;

namespace ERResponder.Feedback
{
    /// <summary>
    /// Green or red outline around an object, drawn by adding an outline material to its mesh
    /// renderers. Added automatically by <see cref="FeedbackService"/>; you don't need to add it by hand.
    /// Wrong (red) wins over valid (green) while it is flashing.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public class OutlineHighlight : MonoBehaviour
    {
        MeshRenderer[] m_Renderers;
        Material m_Applied;
        bool m_Valid;
        float m_WrongUntil = -1f;

        public bool showingValid => m_Applied != null && m_Applied == FeedbackService.validOutline;
        public bool showingWrong => m_Applied != null && m_Applied == FeedbackService.wrongOutline;

        public void SetValid(bool on)
        {
            m_Valid = on;
            Refresh();
        }

        public void FlashWrong(float seconds)
        {
            m_WrongUntil = Time.unscaledTime + seconds;
            Refresh();
        }

        void Update()
        {
            if (m_WrongUntil > 0f && Time.unscaledTime >= m_WrongUntil)
            {
                m_WrongUntil = -1f;
                Refresh();
            }
        }

        void OnDisable()
        {
            m_WrongUntil = -1f;
            m_Valid = false;
            Apply(null);
        }

        void Refresh()
        {
            Material want = m_WrongUntil > 0f ? FeedbackService.wrongOutline
                : m_Valid ? FeedbackService.validOutline : null;
            Apply(want);
        }

        void Apply(Material want)
        {
            if (want == m_Applied) return;
            if (m_Renderers == null)
            {
                // Skip socket markers and other small helpers that belong to someone else.
                var list = new List<MeshRenderer>();
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                    if (r.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>() == null)
                        list.Add(r);
                m_Renderers = list.ToArray();
            }

            foreach (var r in m_Renderers)
            {
                if (r == null) continue;
                var mats = new List<Material>(r.sharedMaterials);
                if (m_Applied != null) mats.Remove(m_Applied);
                if (want != null) mats.Add(want);
                r.sharedMaterials = mats.ToArray();
            }
            m_Applied = want;
        }
    }
}
