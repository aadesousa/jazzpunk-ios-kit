// MovieTexture replacement. Each old movie asset is now a RenderTexture of the same name; the picture comes from
// StreamingAssets/JazzMovies/<name>.mp4 (converted from your copy of the game). Sound was always a separate clip on an AudioSource.
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Video;

namespace JazzShim
{
    public static class JazzMovies
    {
        class Movie { public VideoPlayer player; public bool loop, wanted; }
        static readonly Dictionary<Texture, Movie> open = new Dictionary<Texture, Movie>();
        static Dictionary<string, float> lengths;

        public static Dictionary<string, float> ParseIndex(string text)
        {
            var d = new Dictionary<string, float>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                var p = line.Trim().Split('\t'); float f;
                if (p.Length == 2 && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out f)) d[p[0]] = f;
            }
            return d;
        }

        public static float Duration(Texture t)
        {
            if (lengths == null) { var a = Resources.Load<TextAsset>("jazz_movies"); lengths = ParseIndex(a != null ? a.text : ""); }
            float f; if (t != null && lengths.TryGetValue(t.name, out f)) return f;
            Debug.LogWarning("[JazzPort] no movie length for " + (t != null ? t.name : "null")); return 1f;
        }

        static Movie Get(Texture t, bool create)
        {
            if (t == null) return null;
            Movie m;
            if (open.TryGetValue(t, out m) && m.player != null) return m;
            if (!create) return null;
            var rt = t as RenderTexture;
            if (rt == null) { Debug.LogError("[JazzPort] " + t.name + " is not a movie"); return null; }
            var go = new GameObject("movie " + t.name); Object.DontDestroyOnLoad(go);
            m = new Movie { player = go.AddComponent<VideoPlayer>() };
            var v = m.player;
            v.playOnAwake = false; v.source = VideoSource.Url; v.url = System.IO.Path.Combine(Application.streamingAssetsPath, "JazzMovies/" + t.name + ".mp4");
            v.renderMode = VideoRenderMode.RenderTexture; v.targetTexture = rt; v.audioOutputMode = VideoAudioOutputMode.None;
            v.skipOnDrop = true; v.waitForFirstFrame = true;
            v.errorReceived += (p, e) => Debug.LogError("[JazzPort] movie " + p.url + ": " + e);
            v.loopPointReached += p => { if (!m.loop) m.wanted = false; };
            open[t] = m;
            return m;
        }

        public static void Play(Texture t)
        {
            var m = Get(t, true); if (m == null) return;
            m.wanted = true; m.player.isLooping = m.loop; m.player.Play();
        }
        public static void Stop(Texture t)
        {
            var m = Get(t, false); if (m == null) return;
            m.wanted = false; m.player.Stop();
            var old = RenderTexture.active; RenderTexture.active = (RenderTexture)t; GL.Clear(false, true, Color.black); RenderTexture.active = old;
        }
        // "wanted" covers the moments while the file is still opening, when MovieTexture already said it was playing.
        public static bool IsPlaying(Texture t) { var m = Get(t, false); return m != null && (m.wanted || m.player.isPlaying); }
        public static void SetLoop(Texture t, bool on) { var m = Get(t, true); if (m != null) { m.loop = on; m.player.isLooping = on; } }

        public static string State(Texture t) { var m = Get(t, false); return m == null ? "not open" : (m.player.isPlaying ? "playing" : "not playing") + " at " + m.player.time.ToString("0.00") + " s, frame " + m.player.frame + " of " + m.player.frameCount; }
        public static void PauseAll(bool paused)
        {
            foreach (var m in open.Values) if (m.player != null && m.wanted) { if (paused) m.player.Pause(); else m.player.Play(); }
        }
    }
}
