// v1.13: import settings for the scanned materials in Resources/ScanTex: the _n files are normal maps, the rest are color
// maps; all tile, keep their mipmaps and get sharp filtering at grazing angles (floors, walls seen along their length).
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PanelGame.EditorTools
{
    sealed class ScanTexImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/ScanTex/")) return;
            var ti = (TextureImporter)assetImporter;
            bool normal = System.IO.Path.GetFileNameWithoutExtension(assetPath).EndsWith("_n");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
#endif
