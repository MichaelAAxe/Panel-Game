// v1.12: one click makes a game you launch without Unity. Menu: Up To Code > Build Windows game.
// The game builds itself from code at startup (Bootstrap in GameController.cs), so the build only needs one empty scene.
// Materials are made by script at runtime, so Unity can't see which Standard shader variants the game uses and would
// strip them from a build (see-through glass, leaf cutouts, glowing lights, bumpy surfaces would render wrong). This
// keeps them: a small material per keyword combination in Resources/ShaderKeep, and linear fog switched on in the scene.
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PanelGame.EditorTools
{
    static class BuildGame
    {
        const string ScenePath = "Assets/PanelGame/Scenes/Main.unity";
        const string KeepDir = "Assets/PanelGame/Resources/ShaderKeep";

        [MenuItem("Up To Code/Build Windows game", priority = 1)]
        static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "UpToCode.exe");

        [MenuItem("Up To Code/Build Mac game", priority = 2)]
        static void BuildMac() => Build(BuildTarget.StandaloneOSX, "UpToCode.app");

        [MenuItem("Up To Code/Open last build folder", priority = 20)]
        static void OpenFolder()
        {
            string dir = Path.GetFullPath("Builds");
            if (Directory.Exists(dir)) EditorUtility.RevealInFinder(dir);
            else EditorUtility.DisplayDialog("No build yet", "Build the game first (Up To Code > Build Windows game).", "OK");
        }

        static void Build(BuildTarget target, string exe)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            MakeScene();
            KeepShaderVariants();
            string folder = Path.Combine("Builds", (target == BuildTarget.StandaloneOSX ? "Mac" : "Windows") + "-v" + PanelGame.Core.GameVersion.Number);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(folder, exe),
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            PlayerSettings.bundleVersion = PanelGame.Core.GameVersion.Number;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Built {PanelGame.Core.GameVersion.GameName} v{PanelGame.Core.GameVersion.Number}: {Path.GetFullPath(folder)} ({report.summary.totalSize / (1024 * 1024)} MB)");
                EditorUtility.RevealInFinder(Path.GetFullPath(options.locationPathName));
            }
            else EditorUtility.DisplayDialog("Build failed", $"The build {report.summary.result.ToString().ToLowerInvariant()} with {report.summary.totalErrors} error(s). The Console has the details.", "OK");
        }

        /// <summary>The one scene the build starts in: empty except for its lighting settings (the game makes the rest).</summary>
        static void MakeScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // the game turns linear fog on outdoors (Truck.cs); a scene with fog on keeps those shader variants in the build
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 500f;
            RenderSettings.fogEndDistance = 1000f;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>One material for every keyword combination the game's script-made Standard materials use.</summary>
        static void KeepShaderVariants()
        {
            var standard = Shader.Find("Standard");
            if (standard == null) return;
            Directory.CreateDirectory(KeepDir);
            string[] modes = { "", "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON" };
            int made = 0;
            foreach (var mode in modes)
                for (int bits = 0; bits < 4; bits++)
                {
                    string name = "Keep" + (mode == "" ? "Opaque" : mode.Trim('_')) + ((bits & 1) != 0 ? "_Normal" : "") + ((bits & 2) != 0 ? "_Emission" : "");
                    string path = KeepDir + "/" + name + ".mat";
                    if (File.Exists(path)) continue;
                    var m = new Material(standard);
                    if (mode != "") m.EnableKeyword(mode);
                    m.SetFloat("_Mode", mode == "_ALPHATEST_ON" ? 1 : mode == "_ALPHABLEND_ON" ? 2 : mode == "_ALPHAPREMULTIPLY_ON" ? 3 : 0);
                    if ((bits & 1) != 0) m.EnableKeyword("_NORMALMAP");
                    if ((bits & 2) != 0) m.EnableKeyword("_EMISSION");
                    AssetDatabase.CreateAsset(m, path);
                    made++;
                }
            // v1.14: the scanned models (ModelLib.cs) use a metallic-gloss map with a normal map, opaque and cut out (leaves)
            foreach (var mode in new[] { "", "_ALPHATEST_ON" })
                for (int bits = 0; bits < 2; bits++)
                {
                    string name = "Keep" + (mode == "" ? "Opaque" : mode.Trim('_')) + "_MetalMap" + ((bits & 1) != 0 ? "_Normal" : "");
                    string path = KeepDir + "/" + name + ".mat";
                    if (File.Exists(path)) continue;
                    var m = new Material(standard);
                    if (mode != "") m.EnableKeyword(mode);
                    m.SetFloat("_Mode", mode == "_ALPHATEST_ON" ? 1 : 0);
                    m.EnableKeyword("_METALLICGLOSSMAP");
                    if ((bits & 1) != 0) m.EnableKeyword("_NORMALMAP");
                    AssetDatabase.CreateAsset(m, path);
                    made++;
                }
            if (made > 0) AssetDatabase.SaveAssets();
        }
    }
}
#endif
