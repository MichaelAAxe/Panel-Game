// v1.3 lighting pass: soft shadows from the lights you're near (the house's ceiling lights, the garage shop lights, the
// attic bulb and your flashlight), a longer shadow distance outside, and pixel lighting for every lamp. Point light
// shadows cost six renders each, so only the closest few cast them; the rest light without shadows.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        const int ShadowedLamps = 3;          // ceiling lights near you that cast soft shadows at once
        const float ShadowLampRange = 7f;
        float nextShadowPass;
        readonly List<Light> lampBuf = new List<Light>();

        /// <summary>Called once at startup, after the camera and the key light are set up.</summary>
        void TuneLighting()
        {
            QualitySettings.shadowDistance = 30f;   // the condenser, the van and the yard keep their shadows outside
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 12);
            QualitySettings.realtimeReflectionProbes = true;
            // a slightly warmer, softer ambient so shadowed corners don't go flat gray
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.57f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.4f, 0.37f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.2f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.85f;
        }

        /// <summary>Gives a light soft shadows with biases that suit small rooms (no acne on walls, no peter-panning).</summary>
        static void SoftShadows(Light l, float strength = 0.8f)
        {
            if (l == null) return;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = strength;
            l.shadowBias = 0.02f;
            l.shadowNormalBias = 0.25f;
            l.shadowNearPlane = 0.1f;
            l.renderMode = LightRenderMode.ForcePixel;
        }

        /// <summary>Every few frames: the closest ceiling lights on your level cast shadows, the rest don't.</summary>
        void UpdateLightShadows()
        {
            if (Time.unscaledTime < nextShadowPass || player == null) return;
            nextShadowPass = Time.unscaledTime + 0.25f;
            var p = player.position;
            lampBuf.Clear();
            foreach (var r in rooms) foreach (var l in r.Lights) if (l != null) lampBuf.Add(l);
            foreach (var l in garageLights) if (l != null) lampBuf.Add(l);
            var near = level == Level.Main
                ? lampBuf.Where(l => l.enabled && l.intensity > 0.05f && (l.transform.position - p).sqrMagnitude < ShadowLampRange * ShadowLampRange)
                    .OrderBy(l => (l.transform.position - p).sqrMagnitude).Take(ShadowedLamps).ToList()
                : new List<Light>();
            foreach (var l in lampBuf)
            {
                bool want = near.Contains(l);
                if (want && l.shadows == LightShadows.None) SoftShadows(l, 0.75f);
                else if (!want && l.shadows != LightShadows.None) l.shadows = LightShadows.None;
            }
            // your flashlight casts shadows (offset from your eyes, so you can see them), and so does the attic bulb
            if (flashlight != null && flashlight.shadows == LightShadows.None)
            {
                SoftShadows(flashlight, 0.9f);
                flashlight.transform.localPosition = new Vector3(0.12f, -0.1f, 0.05f);
            }
            if (attic != null)
                foreach (var l in attic.GetComponentsInChildren<Light>())
                    if (l != flashlight && (l.shadows == LightShadows.None) == (level == Level.Attic)) { if (level == Level.Attic) SoftShadows(l, 0.85f); else l.shadows = LightShadows.None; }
            if (crawl != null)
                foreach (var l in crawl.GetComponentsInChildren<Light>())
                    if ((l.shadows == LightShadows.None) == (level == Level.Crawl)) { if (level == Level.Crawl) SoftShadows(l, 0.85f); else l.shadows = LightShadows.None; }
        }
    }
}
