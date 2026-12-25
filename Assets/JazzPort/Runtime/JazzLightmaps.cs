// Unity 4 kept baked lightmaps in the scene and on each renderer. 2022.3 drops both when it opens such a scene,
// so the scene converter stores them here and they are put back when the scene starts.
using UnityEngine;

namespace JazzShim
{
    [DefaultExecutionOrder(-31000)]
    public class JazzLightmaps : MonoBehaviour
    {
        public Texture2D[] maps;
        public Renderer[] renderers;
        public int[] index;
        public Vector4[] scaleOffset;
        public Light[] bakedLights; // already in the lightmaps: they may only light things that have none

        void Awake()
        {
            int first = 0; LightmapData[] all;
            LightmapData[] old = LightmapSettings.lightmaps;
            // additively loaded rooms go after the lightmaps already in use
            if (gameObject.scene.buildIndex >= 0 && UnityEngine.SceneManagement.SceneManager.sceneCount > 1 && old != null) first = old.Length;
            all = new LightmapData[first + maps.Length];
            for (int i = 0; i < first; i++) all[i] = old[i];
            for (int i = 0; i < maps.Length; i++) all[first + i] = new LightmapData { lightmapColor = maps[i] };
            LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional; LightmapSettings.lightmaps = all;
            foreach (var l in bakedLights) if (l != null)
                l.bakingOutput = new LightBakingOutput { isBaked = true, lightmapBakeType = LightmapBakeType.Mixed, mixedLightingMode = MixedLightingMode.Subtractive, probeOcclusionLightIndex = -1, occlusionMaskChannel = -1 };
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) { renderers[i].lightmapIndex = first + index[i]; renderers[i].lightmapScaleOffset = scaleOffset[i]; }
        }
    }
}
