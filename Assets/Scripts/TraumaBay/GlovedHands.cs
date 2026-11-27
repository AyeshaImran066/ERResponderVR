using System.Collections.Generic;
using ERResponder.Rig;
using UnityEngine;

namespace ERResponder.TraumaBay
{
    /// <summary>
    /// Shows the virtual hands as gloved or bare. It finds every hand that has the rig's
    /// ControllerHandPose (both hands in ER_Persistent or a test scene), remembers each renderer's
    /// own materials and swaps them for the glove material on those renderer instances only.
    /// The hand prefabs and HandSkin material are never changed. <see cref="Remove"/> puts the
    /// remembered materials back.
    /// </summary>
    public static class GlovedHands
    {
        static readonly Dictionary<Renderer, Material[]> s_Original = new Dictionary<Renderer, Material[]>();
        static Material s_Glove;

        /// <summary>True while gloves are on.</summary>
        public static bool areGloved => s_Glove != null;

        /// <summary>The glove material currently on the hands, or null.</summary>
        public static Material gloveMaterial => s_Glove;

        // Fresh state for every play session, also when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Original.Clear();
            s_Glove = null;
        }

        /// <summary>Puts gloves on both hands. Returns the number of hands found (2 with the team rig).</summary>
        public static int Wear(Material glove)
        {
            if (glove == null) return 0;
            s_Glove = glove;
            var hands = Object.FindObjectsByType<ControllerHandPose>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var hand in hands)
            {
                foreach (var r in hand.GetComponentsInChildren<Renderer>(true))
                {
                    if (!s_Original.ContainsKey(r)) s_Original[r] = r.sharedMaterials;
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = glove;
                    r.sharedMaterials = mats;
                }
            }
            return hands.Length;
        }

        /// <summary>Takes the gloves off: every hand renderer gets its own materials back.</summary>
        public static void Remove()
        {
            foreach (var pair in s_Original)
                if (pair.Key != null) pair.Key.sharedMaterials = pair.Value;
            s_Original.Clear();
            s_Glove = null;
        }
    }
}
