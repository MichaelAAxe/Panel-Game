// Printed text and logos on surfaces (nameplates, warning labels, brand names): the font's glyph alpha cuts the shape
// out, the color is the ink, and it takes the scene's light like paint would. Pulled toward the camera a little so it
// never fights the surface it's printed on. Used by Runtime/Decals.cs with TextMesh.
Shader "PanelGame/Lit Text"
{
    Properties
    {
        _MainTex ("Font texture", 2D) = "white" {}
        _Color ("Ink", Color) = (0, 0, 0, 1)
        _Glossiness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        LOD 200
        Offset -1, -1

        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff vertex:vert
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;

        struct Input { float2 uv_MainTex; };

        // TextMesh quads face -z and carry no normals: give them one so they light like the surface under them
        void vert(inout appdata_full v)
        {
            v.normal = float3(0, 0, -1);
            v.tangent = float4(1, 0, 0, -1);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = _Color.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = tex2D(_MainTex, IN.uv_MainTex).a * _Color.a;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Transparent/Cutout/VertexLit"
}
