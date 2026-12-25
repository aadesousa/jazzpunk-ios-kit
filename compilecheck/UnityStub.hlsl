#define unity_ColorSpaceGrey float4(0.5, 0.5, 0.5, 0.5)
#define fixed float
#define fixed3 float3
// Stand-in for the parts of Unity's shader includes the port uses, so the translated shaders can be checked with DXC outside Unity.
#define UNITY_INITIALIZE_OUTPUT(t, n) n = (t)0
struct S2 { Texture2D t; SamplerState s; }; struct S3 { Texture3D t; SamplerState s; }; struct SC { TextureCube t; SamplerState s; };
#define sampler2D uniform S2
#define sampler3D uniform S3
#define samplerCUBE uniform SC
#define UNITY_STAGE_DERIV
float4 z_2D(S2 s, float2 u) { return s.t.SampleLevel(s.s, u, 0); } float4 z_2Dl(S2 s, float4 u) { return s.t.SampleLevel(s.s, u.xy, u.w); } float4 z_3D(S3 s, float3 u) { return s.t.SampleLevel(s.s, u, 0); } float4 z_C(SC s, float3 u) { return s.t.SampleLevel(s.s, u, 0); } float4 z_Cl(SC s, float4 u) { return s.t.SampleLevel(s.s, u.xyz, u.w); }
#define tex2D z_2D
#define tex2Dbias z_2Dl
#define tex2Dlod z_2Dl
#define tex3D z_3D
#define texCUBE z_C
#define texCUBElod z_Cl
#define texCUBEbias z_Cl
#define fixed4 float4
Texture2D unity_Lightmap; SamplerState samplerunity_Lightmap;
#define UNITY_SAMPLE_TEX2D(t, u) t.SampleLevel(sampler##t, u, 0)
float4x4 unity_ObjectToWorld, unity_WorldToObject, unity_MatrixV, unity_MatrixVP, unity_MatrixInvV, glstate_matrix_projection, unity_CameraToWorld, unity_WorldToCamera;
#define UNITY_MATRIX_VP unity_MatrixVP
#define UNITY_MATRIX_V unity_MatrixV
#define UNITY_MATRIX_I_V unity_MatrixInvV
#define UNITY_MATRIX_P glstate_matrix_projection
float4 _Time, _SinTime, _CosTime, unity_DeltaTime, _ProjectionParams, _ScreenParams, _ZBufferParams, _WorldSpaceLightPos0, _LightColor0, _SpecColor, unity_LightmapST, _LightPositionRange, _LightShadowData, unity_ShadowFadeCenterAndType, unity_SHAr, unity_SHAg, unity_SHAb, unity_SHBr, unity_SHBg, unity_SHBb, unity_SHC, unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0, unity_4LightAtten0, unity_LightColor[8], glstate_lightmodel_ambient, unity_FogColor;
float3 _WorldSpaceCameraPos;
#if defined(FOG_LINEAR)
#define UNITY_FOG_COORDS(i) float1 fogCoord : TEXCOORD##i;
#define UNITY_TRANSFER_FOG(o, p) o.fogCoord.x = p.z
#define UNITY_APPLY_FOG_COLOR(c, col, f) col.rgb = lerp((f).rgb, (col).rgb, saturate(c.x))
#else
#define UNITY_FOG_COORDS(i)
#define UNITY_TRANSFER_FOG(o, p)
#define UNITY_APPLY_FOG_COLOR(c, col, f)
#endif
#define UNITY_APPLY_FOG(c, col) UNITY_APPLY_FOG_COLOR(c, col, unity_FogColor)
float4 UnityObjectToClipPos(float4 v) { return mul(UNITY_MATRIX_VP, mul(unity_ObjectToWorld, v)); }
