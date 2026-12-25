Shader "Transparent/Cutout/Diffuse"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "IgnoreProjector"="True" "RenderType"="TransparentCutout" }
        CGPROGRAM
        #pragma surface surf Jazz exclude_path:deferred exclude_path:prepass nodynlightmap nodirlightmap nometa alphatest:_Cutoff
        #pragma target 3.0
        #include "JazzLit.cginc"
        sampler2D _MainTex; fixed4 _Color;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex), c = tex * _Color;
            o.Albedo = c.rgb; o.Alpha = c.a;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Transparent/Cutout/VertexLit"
}
