Shader "Reflective/Diffuse"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _ReflectColor ("Reflection Color", Color) = (1,1,1,0.5)
        _Cube ("Reflection Cubemap", Cube) = "" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Jazz exclude_path:deferred exclude_path:prepass nodynlightmap nodirlightmap nometa
        #pragma target 3.0
        #include "JazzLit.cginc"
        sampler2D _MainTex; fixed4 _Color; samplerCUBE _Cube; fixed4 _ReflectColor;
        struct Input { float2 uv_MainTex; float3 worldRefl; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex), c = tex * _Color;
            o.Albedo = c.rgb; o.Alpha = c.a;
            fixed4 refl = texCUBE(_Cube, IN.worldRefl) * tex.a; o.Emission = refl.rgb * _ReflectColor.rgb; o.Alpha = refl.a * _ReflectColor.a;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/VertexLit"
}
