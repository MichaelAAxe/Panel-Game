// v1.6: a real sky (Resources/Sky.shader) instead of a flat blue background: blue overhead, hazy at the horizon to
// match the distance fog, the sun where the daylight comes from, thin clouds. Also feeds the reflection probes, so
// glass and chrome outside reflect sky instead of a flat color.
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        static readonly Color HorizonColor = new Color(0.74f, 0.81f, 0.88f);
        Material skyMat;

        void SetupSky(Light sun)
        {
            var sh = Shader.Find("PanelGame/Sky");
            if (sh == null || !sh.isSupported) return;   // keeps the old flat sky color
            skyMat = new Material(sh);
            skyMat.SetColor("_Horizon", HorizonColor);
            if (sun != null) skyMat.SetVector("_SunDir", -sun.transform.forward);
            RenderSettings.skybox = skyMat;
            cam.clearFlags = CameraClearFlags.Skybox;
        }

        /// <summary>Sky behind the main floor; black in the attic and crawl space.</summary>
        void SkyFor(Level lv)
        {
            if (cam == null) return;
            bool sky = lv == Level.Main && skyMat != null;
            cam.clearFlags = sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        }
    }
}
