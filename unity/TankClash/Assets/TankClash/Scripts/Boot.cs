using UnityEngine;
using UnityEngine.SceneManagement;

namespace TankClash
{
    /// <summary>Starts the game automatically in a scene called "TankClash" (if it has no Game component yet).</summary>
    public static class Boot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (SceneManager.GetActiveScene().name != "TankClash") return;
            if (Object.FindObjectOfType<Game>() != null) return;
            new GameObject("TankClash").AddComponent<Game>();
        }
    }
}
