// SLICE ARMY — zero-setup bootstrap: press Play in ANY scene (even an empty one) and the game builds itself.
// To control placement manually instead, add the SliceArmyGame component to a GameObject in your scene.
using UnityEngine;

namespace SliceArmy
{
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
#if UNITY_2023_1_OR_NEWER
            if (Object.FindFirstObjectByType<SliceArmyGame>() != null) return;
#else
            if (Object.FindObjectOfType<SliceArmyGame>() != null) return;
#endif
            if (Application.isMobilePlatform) { Screen.orientation = ScreenOrientation.Portrait; }
            var go = new GameObject("SliceArmy");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<SliceArmyGame>();
        }
    }
}
