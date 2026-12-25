Shader "Self-Illumin/Diffuse"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _Illum ("Illumin (A)", 2D) = "white" {}
        _EmissionLM ("Emission (Lightmapper)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Jazz exclude_path:deferred exclude_path:prepass nodynlightmap nodirlightmap nometa
        #pragma target 3.0
        #include "JazzLit.cginc"
        sampler2D _MainTex; fixed4 _Color; sampler2D _Illum;
        struct Input { float2 uv_MainTex; float2 uv_Illum; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex), c = tex * _Color;
            o.Albedo = c.rgb; o.Alpha = c.a;
            o.Emission = c.rgb * tex2D(_Illum, IN.uv_Illum).a;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/VertexLit"
}
