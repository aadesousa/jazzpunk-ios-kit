Shader "Particles/VertexLit Blended"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _EmisColor ("Emissive Color", Color) = (0.2,0.2,0.2,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off
        CGPROGRAM
        #pragma surface surf Jazz exclude_path:deferred exclude_path:prepass nodynlightmap nodirlightmap nometa alpha:blend
        #pragma target 3.0
        #include "JazzLit.cginc"
        sampler2D _MainTex; fixed4 _EmisColor;
        struct Input { float2 uv_MainTex; fixed4 color : COLOR; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex), c = tex * IN.color;
            o.Albedo = c.rgb; o.Alpha = c.a;
            o.Emission = tex.rgb * _EmisColor.rgb;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Transparent/VertexLit"
}
