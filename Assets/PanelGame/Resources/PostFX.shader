// Camera effects for the Built-in renderer (Runtime/PostFX.cs): ambient occlusion from the depth buffer (corners, the
// gap behind a breaker, under the car), bloom on bright lamps and daylight, a filmic (ACES) tone curve, a light color
// grade, vignette, a touch of film grain and a sharpen. Each pass reads the camera's image in _MainTex.
Shader "Hidden/PanelGame/PostFX"
{
    Properties { _MainTex ("", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;   float4 _MainTex_TexelSize;
    sampler2D _AOTex;     sampler2D _BloomTex;   float4 _BloomTex_TexelSize;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

    float4 _ProjScale;    // x = 1/P00, y = 1/P11
    float4 _AOParams;     // x radius (m), y intensity, z bias, w max distance
    float4 _BloomParams;  // x threshold, y knee, z intensity, w sample scale
    float4 _Grade;        // x exposure, y contrast, z saturation, w vignette
    float4 _Grade2;       // x grain, y sharpen, z gamma-space flag, w time
    float4 _Tint;         // white balance multiplier
    float2 _BlurDir;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    float RawDepth(float2 uv) { return SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv); }
    float EyeDepth(float2 uv) { return LinearEyeDepth(RawDepth(uv)); }
    float3 ViewPos(float2 uv) { float d = EyeDepth(uv); return float3((uv * 2 - 1) * _ProjScale.xy * d, d); }

    float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

    float3 ToLinear(float3 c) { return _Grade2.z > 0.5 ? c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878) : c; }
    float3 ToOutput(float3 c) { return _Grade2.z > 0.5 ? max(1.055 * pow(max(c, 0), 0.416666667) - 0.055, 0) : c; }

    // ---- pass 0: ambient occlusion (half size). Alchemy-style: samples in a disk whose size is the radius in meters
    // seen at that depth; each sample that sits above the surface (along its normal) darkens it.
    float4 FragAO(v2f i) : SV_Target
    {
        float2 uv = i.uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;   // the camera image can be upside down next to the depth buffer
        #endif
        float3 c = ViewPos(uv);
        if (c.z > _AOParams.w) return float4(1, c.z, 0, 1);
        float2 t = abs(_MainTex_TexelSize.xy);
        float3 r = ViewPos(uv + float2(t.x, 0)), l = ViewPos(uv - float2(t.x, 0));
        float3 u = ViewPos(uv + float2(0, t.y)), d = ViewPos(uv - float2(0, t.y));
        float3 dx = abs(r.z - c.z) < abs(c.z - l.z) ? r - c : c - l;
        float3 dy = abs(u.z - c.z) < abs(c.z - d.z) ? u - c : c - d;
        float3 n = normalize(cross(dy, dx));
        if (n.z > 0) n = -n;

        float R = _AOParams.x;
        float2 radiusUV = R / (c.z * _ProjScale.xy * 2.0);
        float ang = Hash(uv * _MainTex_TexelSize.zw) * 6.2831853;
        const int N = 12;
        float sum = 0;
        [unroll] for (int k = 0; k < N; k++)
        {
            float f = (k + 0.5) / N;
            float a = ang + k * 2.39996323;   // golden angle spiral
            float2 suv = uv + float2(cos(a), sin(a)) * radiusUV * f;
            float3 v = ViewPos(suv) - c;
            float vv = dot(v, v);
            float fall = saturate(1 - vv / (4 * R * R));
            sum += max(0, dot(v, n) - _AOParams.z * c.z) / (vv + 0.0015) * fall;
        }
        float ao = saturate(1 - _AOParams.y * R * sum / N);
        // fade out with distance so the yard doesn't get dirty halos
        ao = lerp(ao, 1, saturate((c.z - _AOParams.w * 0.6) / (_AOParams.w * 0.4)));
        return float4(ao, c.z, 0, 1);
    }

    // ---- pass 1: depth-aware blur of the AO (run twice: across, then down)
    float4 FragBlur(v2f i) : SV_Target
    {
        float4 c = tex2D(_MainTex, i.uv);
        float wsum = 1, s = c.r;
        [unroll] for (int k = 1; k <= 4; k++)
        {
            float2 o = _BlurDir * _MainTex_TexelSize.xy * k;
            float4 a = tex2D(_MainTex, i.uv + o), b = tex2D(_MainTex, i.uv - o);
            float wa = exp(-k * k / 8.0) * saturate(1 - abs(a.g - c.g) / (0.05 * c.g + 0.01));
            float wb = exp(-k * k / 8.0) * saturate(1 - abs(b.g - c.g) / (0.05 * c.g + 0.01));
            s += a.r * wa + b.r * wb; wsum += wa + wb;
        }
        return float4(s / wsum, c.g, 0, 1);
    }

    // ---- pass 2: bloom prefilter (soft threshold) + first downsample
    float3 Box4(sampler2D tex, float2 uv, float2 ts)
    {
        float4 o = ts.xyxy * float4(-1, -1, 1, 1);
        return (tex2D(tex, uv + o.xy).rgb + tex2D(tex, uv + o.zy).rgb + tex2D(tex, uv + o.xw).rgb + tex2D(tex, uv + o.zw).rgb) * 0.25;
    }
    float4 FragPrefilter(v2f i) : SV_Target
    {
        float3 c = ToLinear(Box4(_MainTex, i.uv, _MainTex_TexelSize.xy)) * _Grade.x;
        float br = max(c.r, max(c.g, c.b));
        float soft = clamp(br - _BloomParams.x + _BloomParams.y, 0, 2 * _BloomParams.y);
        soft = soft * soft / (4 * _BloomParams.y + 1e-4);
        float contrib = max(soft, br - _BloomParams.x) / max(br, 1e-4);
        return float4(min(c * contrib, 30), 1);
    }
    // ---- pass 3: downsample
    float4 FragDown(v2f i) : SV_Target { return float4(Box4(_MainTex, i.uv, _MainTex_TexelSize.xy), 1); }
    // ---- pass 4: upsample (tent) added to the level above (blended additively)
    float4 FragUp(v2f i) : SV_Target
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(1, 1, -1, 0) * _BloomParams.w;
        float3 s = tex2D(_MainTex, i.uv - o.xy).rgb + tex2D(_MainTex, i.uv - o.wy).rgb * 2 + tex2D(_MainTex, i.uv - o.zy).rgb
                 + tex2D(_MainTex, i.uv + o.zw).rgb * 2 + tex2D(_MainTex, i.uv).rgb * 4 + tex2D(_MainTex, i.uv + o.xw).rgb * 2
                 + tex2D(_MainTex, i.uv + o.zy).rgb + tex2D(_MainTex, i.uv + o.wy).rgb * 2 + tex2D(_MainTex, i.uv + o.xy).rgb;
        return float4(s / 16, 1);
    }

    // ---- pass 5: the final image
    float3 ACES(float3 x) { return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14)); }

    float4 FragFinal(v2f i) : SV_Target
    {
        float2 ts = abs(_MainTex_TexelSize.xy);
        float3 c = tex2D(_MainTex, i.uv).rgb;
        // sharpen: a little unsharp mask against the four neighbors
        float3 nb = (tex2D(_MainTex, i.uv + float2(ts.x, 0)).rgb + tex2D(_MainTex, i.uv - float2(ts.x, 0)).rgb
                   + tex2D(_MainTex, i.uv + float2(0, ts.y)).rgb + tex2D(_MainTex, i.uv - float2(0, ts.y)).rgb) * 0.25;
        c = max(c + (c - nb) * _Grade2.y, 0);
        c = ToLinear(c);
        float ao = tex2D(_AOTex, i.uv).r;
        c *= ao;
        c *= _Grade.x;                                    // exposure
        c += tex2D(_BloomTex, i.uv).rgb * _BloomParams.z; // bloom
        c *= _Tint.rgb;                                   // white balance
        c = ACES(c);
        // contrast around mid gray (in perceptual space) and saturation
        float3 p = pow(max(c, 0), 1 / 2.2);
        p = saturate((p - 0.5) * _Grade.y + 0.5);
        float lum = dot(p, float3(0.2126, 0.7152, 0.0722));
        p = lerp(lum.xxx, p, _Grade.z);
        // vignette
        float2 v = (i.uv - 0.5) * float2(1.0, 0.75);
        p *= 1 - _Grade.w * smoothstep(0.25, 0.75, dot(v, v) * 2.2);
        // film grain, a hair, stronger in the shadows
        float g = Hash(i.uv * _MainTex_TexelSize.zw + _Grade2.w * 37.0) - 0.5;
        p += g * _Grade2.x * (1 - lum * 0.7);
        c = pow(saturate(p), 2.2);
        return float4(ToOutput(c), 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment FragAO
               #pragma target 3.0
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment FragBlur
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment FragPrefilter
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment FragDown
               ENDCG }
        Pass { Blend One One
               CGPROGRAM
               #pragma vertex vert
               #pragma fragment FragUp
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment FragFinal
               #pragma target 3.0
               ENDCG }
    }
    Fallback Off
}
