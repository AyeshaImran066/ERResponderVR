using UnityEngine;
using UnityEngine.SceneManagement;

namespace ERResponder.Core
{
    /// <summary>
    /// Lives in ER_Persistent. Loads the room scenes additively so the user can walk
    /// between rooms with no loading screen. Scenes already open in the editor are skipped.
    /// </summary>
    public class ERSceneLoader : MonoBehaviour
    {
        [SerializeField] string[] m_RoomScenes = { "ER_TriageBay", "ER_Corridor", "ER_TraumaBay" };
        [SerializeField] bool m_LoadOnAwake = true;

        void Awake()
        {
            if (m_LoadOnAwake) LoadRooms();
        }

        public void LoadRooms()
        {
            foreach (var sceneName in m_RoomScenes)
            {
                if (string.IsNullOrEmpty(sceneName) || SceneManager.GetSceneByName(sceneName).isLoaded) continue;
                if (!Application.CanStreamedLevelBeLoaded(sceneName))
                {
                    Debug.LogWarning($"[ERSceneLoader] Scene '{sceneName}' is not in the build scene list.", this);
                    continue;
                }
                SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            }
        }
    }
}
