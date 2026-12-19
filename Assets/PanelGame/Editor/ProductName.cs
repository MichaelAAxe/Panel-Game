// Keeps the Unity project's product name (the window title and the built game's name) in step with the game's name,
// and the project in linear color space (v1.6).
#if UNITY_EDITOR
using UnityEditor;

namespace PanelGame.EditorTools
{
    [InitializeOnLoad]
    static class ProductName
    {
        static ProductName()
        {
            if (PlayerSettings.productName != PanelGame.Core.GameVersion.GameName)
                PlayerSettings.productName = PanelGame.Core.GameVersion.GameName;
            // v1.6: realistic lighting needs linear color (light adds up the way it does in real life; the camera
            // effects in PostFX.cs also expect it). Unity reimports textures once when this changes.
            if (PlayerSettings.colorSpace != UnityEngine.ColorSpace.Linear)
                PlayerSettings.colorSpace = UnityEngine.ColorSpace.Linear;
        }
    }
}
#endif
