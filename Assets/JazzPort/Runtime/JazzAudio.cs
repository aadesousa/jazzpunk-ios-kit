// In Unity 4 a sound clip itself was 2D or 3D; now the AudioSource decides. The builder fixed the sources saved in scenes; this
// does the same whenever a script puts another clip on a source. The names of the 2D clips come from the converted project.
using System.Collections.Generic;
using UnityEngine;

namespace JazzShim
{
    public static class JazzAudio
    {
        static HashSet<string> flat;
        static readonly Dictionary<AudioSource, float> wanted = new Dictionary<AudioSource, float>(); // the source's own 3D share

        public static HashSet<string> ParseList(string text)
        {
            var h = new HashSet<string>(); foreach (var l in (text ?? "").Split('\n')) if (l.Trim('\r').Length > 0) h.Add(l.Trim('\r')); return h;
        }
        public static bool Is2D(AudioClip c)
        {
            if (flat == null) { var a = Resources.Load<TextAsset>("jazz_clips2d"); flat = ParseList(a != null ? a.text : ""); }
            return c != null && flat.Contains(c.name);
        }
        static float Wanted(AudioSource s)
        {
            float v; if (wanted.TryGetValue(s, out v)) return v;
            return s.clip != null && Is2D(s.clip) ? 1f : s.spatialBlend; // a source the builder set to 2D had 3D share 1 before
        }
        public static void SetClip(AudioSource s, AudioClip c)
        {
            float w = Wanted(s); if (wanted.Count > 4000) wanted.Clear(); wanted[s] = w;
            s.clip = c; if (c != null) s.spatialBlend = Is2D(c) ? 0f : w;
        }
        public static float GetPanLevel(AudioSource s) { return Wanted(s); }
        public static void SetPanLevel(AudioSource s, float v) { wanted[s] = v; s.spatialBlend = Is2D(s.clip) ? 0f : v; }
        public static void PlayOneShot(AudioSource s, AudioClip c, float volume)
        {
            if (!s.isPlaying && c != null) { float w = Wanted(s); wanted[s] = w; s.spatialBlend = Is2D(c) ? 0f : w; }
            s.PlayOneShot(c, volume);
        }
    }
}
