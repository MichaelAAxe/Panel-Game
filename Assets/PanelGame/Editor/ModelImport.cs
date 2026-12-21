// v1.14: import settings for the scanned models' maps in Resources/Models (Runtime/ModelLib.cs loads them): <id>_n files
// are normal maps, <id>_m files hold data (metallic, occlusion, smoothness) and must not be color-corrected, <id>_d files
// are color maps (the PNG ones carry the leaf cut-out in their alpha). The .bytes meshes need no settings.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PanelGame.EditorTools
{
    sealed class ModelImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/Models/")) return;
            var ti = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool normal = name.EndsWith("_n"), mask = name.EndsWith("_m");
            bool alpha = !normal && !mask && path.ToLowerInvariant().EndsWith(".png");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal && !mask;
            if (!normal)
            {
                ti.alphaSource = alpha || mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = alpha;
            }
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            if (alpha) ti.mipMapsPreserveCoverage = true;   // leaves keep their shape in the distance
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
#endif
