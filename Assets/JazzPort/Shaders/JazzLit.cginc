// Modelled on Unity's built-in lighting code (Lighting.cginc, UnityGlobalIllumination.cginc), Copyright (c) 2016 Unity Technologies, MIT licence: see THIRD-PARTY-NOTICES.md.
// Lighting the way Unity 4 did it, for the port's versions of Unity's standard shaders. Light strengths are already doubled by the project
// builder and the patched scripts, so the old hidden "times 2" is not repeated here.
#ifndef JAZZ_LIT
#define JAZZ_LIT
#include "Lighting.cginc"
inline half4 JazzLight(SurfaceOutput s, UnityGI gi, half3 spec)
{
    half4 c; c.rgb = s.Albedo * gi.light.color * max(0, dot(s.Normal, gi.light.dir)) + gi.light.color * _SpecColor.rgb * spec + s.Albedo * gi.indirect.diffuse; c.a = s.Alpha; return c;
}
inline void JazzGI(SurfaceOutput s, UnityGIInput data, inout UnityGI gi)
{
    ResetUnityGI(gi); gi.light = data.light; gi.light.color *= data.atten;
#if defined(LIGHTMAP_ON)
    half4 t = UNITY_SAMPLE_TEX2D(unity_Lightmap, data.lightmapUV.xy); half3 lm = 8 * t.a * t.rgb; // Unity 4 desktop encoding, kept in the picture files
    #if defined(SHADOWS_SCREEN)
    lm = max(min(lm, data.atten * 2 * t.rgb), lm * data.atten);
    #endif
    gi.indirect.diffuse = lm; gi.light.color = 0; // the main light is in the lightmap already
#elif UNITY_SHOULD_SAMPLE_SH
    gi.indirect.diffuse = ShadeSHPerPixel(s.Normal, data.ambient, data.worldPos);
#endif
}
half4 LightingJazz(SurfaceOutput s, half3 viewDir, UnityGI gi) { return JazzLight(s, gi, 0); }
void LightingJazz_GI(SurfaceOutput s, UnityGIInput data, inout UnityGI gi) { JazzGI(s, data, gi); }
half4 LightingJazzSpec(SurfaceOutput s, half3 viewDir, UnityGI gi)
{
    half nh = max(0, dot(s.Normal, normalize(gi.light.dir + viewDir))); return JazzLight(s, gi, pow(nh, s.Specular * 128) * s.Gloss);
}
void LightingJazzSpec_GI(SurfaceOutput s, UnityGIInput data, inout UnityGI gi) { JazzGI(s, data, gi); }
#endif
