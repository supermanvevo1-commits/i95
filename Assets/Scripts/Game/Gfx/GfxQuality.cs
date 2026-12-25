using UnityEngine;

namespace SurviveI95.Game
{
    /// <summary>How much of the heavier picture work this computer does: the GRAPHICS line on the pause page, remembered between games.
    /// The surfaces, skin, car paint, rim light and bloom are on at every setting; this decides the fog, the rain and its mirror.</summary>
    public static class GfxQuality
    {
        public static readonly string[] Names = { "LOW", "MEDIUM", "HIGH" };
        static int level = -1;

        public static int Level
        {
            get { if (level < 0) level = Mathf.Clamp(PlayerPrefs.GetInt("gfxQuality", 2), 0, 2); return level; }
            set { level = (value % 3 + 3) % 3; PlayerPrefs.SetInt("gfxQuality", level); Use(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start() { level = -1; Use(); }

        public static void Use()
        {
            VolumetricFog.On = Level > 0; VolumetricFog.Steps = Level == 2 ? 24 : 14;
            RainMirror.Size = Level == 2 ? .5f : Level == 1 ? .3f : 0f; RainMirror.Far = Level == 2 ? 280f : 130f; // the mirror costs mostly by how far it sees
            RainFall.Most = Level == 2 ? 9000 : Level == 1 ? 6000 : 3500;
        }
    }
}
