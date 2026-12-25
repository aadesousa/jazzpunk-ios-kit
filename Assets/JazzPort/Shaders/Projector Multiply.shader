Shader "Projector/Multiply"
{
    Properties
    {
        _ShadowTex ("Cookie", 2D) = "gray" {}
        _FalloffTex ("FallOff", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend DstColor Zero
            ColorMask RGB
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Projector.cginc"
            fixed4 frag(Beam i) : SV_Target // darkens what is there, white leaves it alone
            {
                fixed3 tint = 1 - Strength(i) * (1 - Slide(i).rgb);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, tint, fixed3(1,1,1)); return fixed4(tint, 1);
            }
            ENDCG
        }
    }
}
