// The daytime sky you see out the garage door and the windows (v1.6): a deep blue overhead fading to a pale, hazy
// horizon that matches the distance fog, a soft sun with a glow around it, and a few drifting high clouds.
// Set as RenderSettings.skybox by Runtime/Sky.cs.
Shader "PanelGame/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.24, 0.45, 0.78, 1)
        _Horizon ("Horizon", Color) = (0.72, 0.8, 0.88, 1)
        _Ground ("Below horizon", Color) = (0.42, 0.44, 0.4, 1)
        _SunDir ("Sun direction (toward the sun)", Vector) = (0.4, 0.6, -0.3, 0)
        _SunColor ("Sun", Color) = (1, 0.95, 0.85, 1)
        _Clouds ("Cloud amount", Range(0, 1)) = 0.45
        _Exposure ("Exposure", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Zenith, _Horizon, _Ground, _SunColor;
            float4 _SunDir;
            half _Clouds, _Exposure;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 5; k++) { s += noise(p) * a; p *= 2.03; a *= 0.5; } return s; }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;
                // sky gradient: quick to blue overhead, a wide pale band at the horizon
                float t = pow(saturate(up), 0.45);
                half3 col = lerp(_Horizon.rgb, _Zenith.rgb, t);
                // below the horizon: blends into a hazy ground color (you never see far enough to see it clearly)
                col = lerp(col, _Ground.rgb, smoothstep(0.0, -0.08, up));
                // sun disc and glow
                float3 sd = normalize(_SunDir.xyz);
                float cs = saturate(dot(d, sd));
                col += _SunColor.rgb * (pow(cs, 900) * 30 + pow(cs, 60) * 0.35 + pow(cs, 6) * 0.08);
                // high thin clouds, flattened toward the horizon, drifting slowly
                if (up > 0.01)
                {
                    float2 uv = d.xz / (up + 0.12) * 1.4 + _Time.y * float2(0.004, 0.002);
                    float c = fbm(uv * 1.7);
                    c = smoothstep(1 - _Clouds, 1.05 - _Clouds * 0.5, c);
                    half3 cloud = lerp(half3(0.86, 0.88, 0.92), half3(1, 0.98, 0.95), pow(cs, 4));
                    col = lerp(col, cloud, c * 0.85 * smoothstep(0.01, 0.15, up));
                }
                return half4(col * _Exposure, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
