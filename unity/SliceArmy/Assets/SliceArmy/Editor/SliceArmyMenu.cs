// SLICE ARMY — editor helper: one click to set up iPhone portrait player settings.
using UnityEditor;
using UnityEngine;

namespace SliceArmy.EditorTools
{
    public static class SliceArmyMenu
    {
        [MenuItem("Slice Army/Configure Project for iPhone (Portrait)")]
        static void ConfigurePortrait()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            Debug.Log("Slice Army: portrait orientation set. In the Game view pick a portrait resolution (e.g. 1170x2532) or keep Free Aspect to see the phone frame.");
        }
    }
}
