Shader "Transparent/Bumped Diffuse"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _BumpMap ("Normalmap", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        CGPROGRAM
        #pragma surface surf Jazz exclude_path:deferred exclude_path:prepass nodynlightmap nodirlightmap nometa alpha:blend
        #pragma target 3.0
        #include "JazzLit.cginc"
        sampler2D _MainTex; fixed4 _Color; sampler2D _BumpMap;
        struct Input { float2 uv_MainTex; float2 uv_BumpMap; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex), c = tex * _Color;
            o.Albedo = c.rgb; o.Alpha = c.a;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Transparent/VertexLit"
}
