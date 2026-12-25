Shader "Transparent/VertexLit2"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _SpecColor ("Specular Color", Color) = (0.5,0.5,0.5,1)
        _Shininess ("Shininess", Range(0.01,1)) = 0.078125
        _Emission ("Emissive Color", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        CGPROGRAM
        #pragma surface surf JazzSpec exclude_path:deferred exclude_path:prepass nodynlightmap nodirlightmap nometa alpha:blend
        #pragma target 3.0
        #include "JazzLit.cginc"
        sampler2D _MainTex; fixed4 _Color; half _Shininess; fixed4 _Emission;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex), c = tex * _Color;
            o.Albedo = c.rgb; o.Alpha = c.a;
            o.Gloss = 1; o.Specular = _Shininess;
            o.Emission = tex.rgb * _Emission.rgb;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Transparent/VertexLit"
}
