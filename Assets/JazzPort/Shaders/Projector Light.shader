Shader "Projector/Light"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _ShadowTex ("Cookie", 2D) = "" {}
        _FalloffTex ("FallOff", 2D) = "" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend DstColor One
            ColorMask RGB
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Projector.cginc"
            fixed4 frag(Beam i) : SV_Target // brightens what is there, black adds nothing
            {
                fixed3 glow = Slide(i).rgb * _Color.rgb * Strength(i);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, glow, fixed3(0,0,0)); return fixed4(glow, 1);
            }
            ENDCG
        }
    }
}
