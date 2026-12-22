using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ERResponder.Comfort
{
    /// <summary>
    /// While a hand holds this item, its colliders are on the "Ignore Raycast" layer, so the item no longer blocks the
    /// teleport arc of the hand that holds it. The layers are put back when it is let go.
    /// </summary>
    [DisallowMultipleComponent]
    public class HeldItemPassThrough : MonoBehaviour
    {
        public const int HeldLayer = 2;   // built-in "Ignore Raycast"

        XRGrabInteractable m_Grab;
        readonly Dictionary<GameObject, int> m_Layers = new Dictionary<GameObject, int>();

        public static void AddToAll()
        {
            foreach (var grab in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (grab.GetComponent<HeldItemPassThrough>() == null) grab.gameObject.AddComponent<HeldItemPassThrough>();
        }

        void OnEnable()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Grab.selectEntered.AddListener(OnSelectEntered);
            m_Grab.selectExited.AddListener(OnSelectExited);
            Refresh();
        }

        void OnDisable()
        {
            m_Grab.selectEntered.RemoveListener(OnSelectEntered);
            m_Grab.selectExited.RemoveListener(OnSelectExited);
            Restore();
        }

        void OnSelectEntered(SelectEnterEventArgs args) => Refresh();
        void OnSelectExited(SelectExitEventArgs args) => Refresh();

        void Refresh()
        {
            bool held = false;
            foreach (var i in m_Grab.interactorsSelecting) if (!(i is XRSocketInteractor)) held = true;
            if (!held) { Restore(); return; }
            if (m_Layers.Count > 0) return;
            foreach (var c in m_Grab.colliders)
            {
                if (c == null || m_Layers.ContainsKey(c.gameObject)) continue;
                m_Layers[c.gameObject] = c.gameObject.layer;
                c.gameObject.layer = HeldLayer;
            }
        }

        void Restore()
        {
            foreach (var p in m_Layers) if (p.Key != null) p.Key.layer = p.Value;
            m_Layers.Clear();
        }
    }
}
