Shader "Transparent/Parallax Specular"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _SpecColor ("Specular Color", Color) = (0.5,0.5,0.5,1)
        _Shininess ("Shininess", Range(0.01,1)) = 0.078125
        _BumpMap ("Normalmap", 2D) = "bump" {}
        _Parallax ("Height", Range(0.005,0.08)) = 0.02
        _ParallaxMap ("Heightmap (A)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        CGPROGRAM
        #pragma surface surf JazzSpec exclude_path:deferred exclude_path:prepass nodynlightmap nodirlightmap nometa alpha:blend
        #pragma target 3.0
        #include "JazzLit.cginc"
        sampler2D _MainTex; fixed4 _Color; half _Shininess; sampler2D _BumpMap; sampler2D _ParallaxMap; float _Parallax;
        struct Input { float2 uv_MainTex; float2 uv_BumpMap; float3 viewDir; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 off = ParallaxOffset(tex2D(_ParallaxMap, IN.uv_BumpMap).w, _Parallax, IN.viewDir); IN.uv_MainTex += off; IN.uv_BumpMap += off;
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex), c = tex * _Color;
            o.Albedo = c.rgb; o.Alpha = c.a;
            o.Gloss = tex.a; o.Specular = _Shininess;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Transparent/VertexLit"
}
