// Keeps the Unity project's product name (the window title and the built game's name) in step with the game's name.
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
        }
    }
}
#endif
