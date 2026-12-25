// Our own small projector: a picture thrown onto the scene, faded by a ramp along the beam.
#include "UnityCG.cginc"
sampler2D _ShadowTex, _FalloffTex; fixed4 _Color; float4x4 unity_Projector, unity_ProjectorClip;
struct Beam { float4 pos : SV_POSITION; float3 slide : TEXCOORD0; float3 ramp : TEXCOORD1; UNITY_FOG_COORDS(2) };
Beam vert(float4 vertex : POSITION)
{
    Beam o; float4 s = mul(unity_Projector, vertex), r = mul(unity_ProjectorClip, vertex);
    o.pos = UnityObjectToClipPos(vertex); o.slide = s.xyw; o.ramp = r.xyw; UNITY_TRANSFER_FOG(o, o.pos); return o;
}
fixed4 Slide(Beam i) { return tex2D(_ShadowTex, i.slide.xy / i.slide.z); }
fixed Strength(Beam i) { return tex2D(_FalloffTex, i.ramp.xy / i.ramp.z).a; }
