// v1.6 camera effects (Built-in renderer, no packages): ambient occlusion, bloom, a filmic tone curve, a light color
// grade, vignette, film grain and a sharpen, in one OnRenderImage pass on the main camera. Shader: Resources/PostFX.shader.
// F5 turns the effects on and off (a quick check, or for a slow PC); the choice is saved.
using UnityEngine;

namespace PanelGame
{
    [RequireComponent(typeof(Camera))]
    public sealed class PostFX : MonoBehaviour
    {
        public static bool Enabled = true;
        const string PrefKey = "mes.postfx";

        [Header("Ambient occlusion")]
        public float aoRadius = 0.32f;      // meters
        public float aoIntensity = 1.1f;
        public float aoMaxDistance = 18f;
        [Header("Bloom")]
        public float bloomThreshold = 1.05f;
        public float bloomKnee = 0.5f;
        public float bloomIntensity = 0.32f;
        [Header("Grade")]
        public float exposure = 1.32f;
        public float contrast = 1.06f;
        public float saturation = 0.94f;
        public float vignette = 0.22f;
        public float grain = 0.018f;
        public float sharpen = 0.22f;
        public Color whiteBalance = new Color(1.02f, 1f, 0.97f);

        Material mat;
        Camera cam;
        const int Levels = 6;
        readonly RenderTexture[] chain = new RenderTexture[Levels];

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            Enabled = PlayerPrefs.GetInt(PrefKey, 1) == 1;
            var sh = Shader.Find("Hidden/PanelGame/PostFX");
            if (sh != null && sh.isSupported) mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        void OnDisable() { if (mat != null) Destroy(mat); }

        public static void Toggle()
        {
            Enabled = !Enabled;
            PlayerPrefs.SetInt(PrefKey, Enabled ? 1 : 0);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!Enabled || mat == null) { Graphics.Blit(src, dst); return; }
            int w = src.width, h = src.height;
            var p = cam.projectionMatrix;
            mat.SetVector("_ProjScale", new Vector4(1f / p[0, 0], 1f / p[1, 1], 0, 0));
            mat.SetVector("_AOParams", new Vector4(aoRadius, aoIntensity, 0.012f, aoMaxDistance));
            mat.SetVector("_BloomParams", new Vector4(bloomThreshold, bloomKnee, bloomIntensity, 1f));
            mat.SetVector("_Grade", new Vector4(exposure, contrast, saturation, vignette));
            bool gamma = QualitySettings.activeColorSpace == ColorSpace.Gamma;
            mat.SetVector("_Grade2", new Vector4(grain, sharpen, gamma ? 1f : 0f, Time.unscaledTime % 10f));
            mat.SetColor("_Tint", whiteBalance);

            var fmt = src.format == RenderTextureFormat.ARGBHalf || src.format == RenderTextureFormat.DefaultHDR ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            // ambient occlusion at half size, blurred across and down
            int aw = Mathf.Max(1, w / 2), ah = Mathf.Max(1, h / 2);
            var ao = RenderTexture.GetTemporary(aw, ah, 0, RenderTextureFormat.RGHalf);
            var ao2 = RenderTexture.GetTemporary(aw, ah, 0, RenderTextureFormat.RGHalf);
            ao.filterMode = ao2.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, ao, mat, 0);
            mat.SetVector("_BlurDir", new Vector2(1, 0)); Graphics.Blit(ao, ao2, mat, 1);
            mat.SetVector("_BlurDir", new Vector2(0, 1)); Graphics.Blit(ao2, ao, mat, 1);
            mat.SetTexture("_AOTex", ao);

            // bloom: soft threshold, then a chain of halvings, then back up with a tent filter
            int bw = Mathf.Max(1, w / 2), bh = Mathf.Max(1, h / 2), n = 0;
            for (; n < Levels; n++)
            {
                chain[n] = RenderTexture.GetTemporary(bw, bh, 0, fmt);
                chain[n].filterMode = FilterMode.Bilinear;
                if (n == 0) Graphics.Blit(src, chain[0], mat, 2);
                else Graphics.Blit(chain[n - 1], chain[n], mat, 3);
                bw /= 2; bh /= 2;
                if (bw < 4 || bh < 4) { n++; break; }
            }
            for (int i = n - 1; i > 0; i--) Graphics.Blit(chain[i], chain[i - 1], mat, 4);
            mat.SetTexture("_BloomTex", chain[0]);

            Graphics.Blit(src, dst, mat, 5);

            for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
            RenderTexture.ReleaseTemporary(ao);
            RenderTexture.ReleaseTemporary(ao2);
        }
    }
}
