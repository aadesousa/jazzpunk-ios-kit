// Replacements for Unity 4 calls that Unity 2022.3 no longer has. tools/JazzPatch points the game's assemblies here.
// Rule used by the patcher: instance method  X.Name(args)  becomes  static Compat.X_Name(X self, args).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace JazzShim
{
    public static class Compat
    {
        // ---- component shortcuts removed in Unity 5 ----
        public static Animation Component_get_animation(Component c) { return c.GetComponent<Animation>(); }
        public static AudioSource Component_get_audio(Component c) { return c.GetComponent<AudioSource>(); }
        public static Camera Component_get_camera(Component c) { return c.GetComponent<Camera>(); }
        public static Collider Component_get_collider(Component c) { return c.GetComponent<Collider>(); }
        public static Light Component_get_light(Component c) { return c.GetComponent<Light>(); }
        public static ParticleSystem Component_get_particleSystem(Component c) { return c.GetComponent<ParticleSystem>(); }
        public static Renderer Component_get_renderer(Component c) { return c.GetComponent<Renderer>(); }
        public static Rigidbody Component_get_rigidbody(Component c) { return c.GetComponent<Rigidbody>(); }
        public static ParticleEmitter Component_get_particleEmitter(Component c) { return c.GetComponent<ParticleEmitter>(); }
        public static GUIText Component_get_guiText(Component c) { return c.GetComponent<GUIText>(); }
        public static GUITexture Component_get_guiTexture(Component c) { return c.GetComponent<GUITexture>(); }
        public static Animation GameObject_get_animation(GameObject g) { return g.GetComponent<Animation>(); }
        public static AudioSource GameObject_get_audio(GameObject g) { return g.GetComponent<AudioSource>(); }
        public static Camera GameObject_get_camera(GameObject g) { return g.GetComponent<Camera>(); }
        public static Collider GameObject_get_collider(GameObject g) { return g.GetComponent<Collider>(); }
        public static Light GameObject_get_light(GameObject g) { return g.GetComponent<Light>(); }
        public static ParticleSystem GameObject_get_particleSystem(GameObject g) { return g.GetComponent<ParticleSystem>(); }
        public static Renderer GameObject_get_renderer(GameObject g) { return g.GetComponent<Renderer>(); }
        public static Rigidbody GameObject_get_rigidbody(GameObject g) { return g.GetComponent<Rigidbody>(); }
        public static ParticleEmitter GameObject_get_particleEmitter(GameObject g) { return g.GetComponent<ParticleEmitter>(); }
        public static GUIText GameObject_get_guiText(GameObject g) { return g.GetComponent<GUIText>(); }
        public static GUITexture GameObject_get_guiTexture(GameObject g) { return g.GetComponent<GUITexture>(); }

        // Unity 4: Component.active was the GameObject's active flag.
        public static void Component_set_active(Component c, bool on) { c.gameObject.SetActive(on); }

        // ---- AddComponent("Name") ----
        static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>();
        public static Component GameObject_AddComponent(GameObject g, string name)
        {
            Type t = FindType(name);
            if (t == null) { Debug.LogError("[JazzPort] AddComponent: no type called " + name); return null; }
            var c = g.AddComponent(t); if (c is Rigidbody) Solid((Rigidbody)c); return c;
        }
        public static Type FindType(string name)
        {
            Type t;
            if (typeCache.TryGetValue(name, out t)) return t;
            switch (name)
            {
                case "GUIText": t = typeof(GUIText); break;
                case "GUITexture": t = typeof(GUITexture); break;
                case "ParticleEmitter": case "EllipsoidParticleEmitter": t = typeof(ParticleEmitter); break;
                default:
                    foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        t = a.GetType(name) ?? a.GetType("UnityEngine." + name);
                        if (t != null && typeof(Component).IsAssignableFrom(t)) break;
                        t = null;
                    }
                    break;
            }
            typeCache[name] = t;
            return t;
        }

        // ---- lights: Unity 5 dropped the hidden 2x in the shaders and doubles saved intensities on import, so script values need it too ----
        public static float Light_get_intensity(Light l) { return l.intensity * 0.5f; }
        public static void Light_set_intensity(Light l, float v) { l.intensity = v * 2f; }

        // ---- audio ----
        public static float AudioSource_get_pan(AudioSource s) { return s.panStereo; }
        public static void AudioSource_set_pan(AudioSource s, float v) { s.panStereo = v; }
        public static float AudioSource_get_panLevel(AudioSource s) { return JazzAudio.GetPanLevel(s); }
        public static void AudioSource_set_panLevel(AudioSource s, float v) { JazzAudio.SetPanLevel(s, v); }
        public static void AudioClip_GetData(AudioClip c, float[] d, int o) { c.GetData(d, o); }
        public static void AudioClip_SetData(AudioClip c, float[] d, int o) { c.SetData(d, o); }

        // ---- meshes ----
        public static Vector2[] Mesh_get_uv1(Mesh m) { return m.uv2; }
        public static void Mesh_set_uv1(Mesh m, Vector2[] v) { m.uv2 = v; }
        public static int[] Mesh_GetTriangleStrip(Mesh m, int sub) { return StripTools.FromTriangles(m.GetTriangles(sub)); }
        public static void Mesh_SetTriangleStrip(Mesh m, int[] strip, int sub) { m.SetTriangles(StripTools.ToTriangles(strip), sub); }
        public static void MeshCollider_set_mesh(MeshCollider c, Mesh m) { c.sharedMesh = m; }
        public static bool MeshCollider_get_smoothSphereCollisions(MeshCollider c) { return false; }
        public static void MeshCollider_set_smoothSphereCollisions(MeshCollider c, bool v) { }

        // ---- images ----
        public static bool Texture2D_LoadImage(Texture2D t, byte[] d) { return ImageConversion.LoadImage(t, d); }
        public static byte[] Texture2D_EncodeToPNG(Texture2D t) { return ImageConversion.EncodeToPNG(t); }

        // ---- joints: spring and damper moved to SoftJointLimitSpring; the swing/twist springs keep Unity's default (stiff) ----
        public static void SoftJointLimit_set_spring(ref SoftJointLimit l, float v) { }
        public static void SoftJointLimit_set_damper(ref SoftJointLimit l, float v) { }

        // ---- camera, screen, application ----
        public static float Camera_get_pixelWidth(Camera c) { return c.pixelWidth; }
        public static float Camera_get_pixelHeight(Camera c) { return c.pixelHeight; }
        public static bool Application_get_isWebPlayer() { return false; }
        public static void AudioSource_set_clip(AudioSource s, AudioClip c) { JazzAudio.SetClip(s, c); }
        public static void AudioSource_PlayOneShot(AudioSource s, AudioClip c) { JazzAudio.PlayOneShot(s, c, 1f); }
        public static void AudioSource_PlayOneShot(AudioSource s, AudioClip c, float volume) { JazzAudio.PlayOneShot(s, c, volume); }

        // A moving body may no longer have a hollow mesh collider: it would fall through everything. Its convex hull is the closest thing.
        // A moving body may not have a hollow mesh any more, so it becomes solid. Two hollow meshes never touched each other in Unity 4, and the
        // levels count on it (the bathroom door in Ikayaki Alley falls through its frame onto a box put there for it), so that stays.
        static readonly HashSet<Collider> wasHollow = new HashSet<Collider>();
        public static void Solid(Rigidbody b)
        {
            MeshCollider[] all = null; wasHollow.RemoveWhere(c => c == null);
            foreach (var m in b.GetComponentsInChildren<MeshCollider>(true))
            {
                if (m.convex) continue;
                if (all == null) all = UnityEngine.Object.FindObjectsOfType<MeshCollider>();
                m.convex = true; wasHollow.Add(m); foreach (var o in all) if (o != m && (!o.convex || wasHollow.Contains(o))) Physics.IgnoreCollision(m, o);
            }
        }
        // hollow meshes cannot be triggers any more: filled in while they are one, hollow again afterwards (else a bent wall comes back as a solid block)
        static readonly HashSet<MeshCollider> filled = new HashSet<MeshCollider>();
        public static void Collider_set_isTrigger(Collider c, bool v)
        {
            var m = c as MeshCollider; if (v && m != null && !m.convex) { m.convex = true; filled.RemoveWhere(o => o == null); filled.Add(m); }
            c.isTrigger = v; if (v || m == null || !filled.Remove(m)) return;
            var b = m.attachedRigidbody; if (b == null || b.isKinematic) m.convex = false; else wasHollow.Add(m);
        }
        public static Texture NewTexture() { return new Texture2D(1, 1, TextureFormat.RGBA32, false); }
        public static void Rigidbody_set_isKinematic(Rigidbody b, bool v) { if (!v) Solid(b); b.isKinematic = v; }
        // iTween moves a body by setting its place, putting it back and then asking physics to move it there. When it moves and turns a body in the
        // same step, the second putting-back now cancels the first request (Unity 4 kept both), and the thing stands still: ask for both again.
        class Wish { public bool move, turn; public Vector3 to; public Quaternion as_; }
        static readonly Dictionary<Rigidbody, Wish> wishes = new Dictionary<Rigidbody, Wish>(); static float wishStep = -1f;
        static Wish WishOf(Rigidbody b)
        {
            if (Time.fixedTime != wishStep) { wishStep = Time.fixedTime; wishes.Clear(); }
            Wish w; if (!wishes.TryGetValue(b, out w)) wishes[b] = w = new Wish(); return w;
        }
        static void Ask(Rigidbody b, Wish w)
        {
            if (w.move && w.turn) Physics.SyncTransforms();
            if (w.move) b.MovePosition(w.to); if (w.turn) b.MoveRotation(w.as_);
        }
        public static void Rigidbody_MovePosition(Rigidbody b, Vector3 to) { if (!b.isKinematic) { b.MovePosition(to); return; } var w = WishOf(b); w.move = true; w.to = to; Ask(b, w); }
        public static void Rigidbody_MoveRotation(Rigidbody b, Quaternion r) { if (!b.isKinematic) { b.MoveRotation(r); return; } var w = WishOf(b); w.turn = true; w.as_ = r; Ask(b, w); }
        public static Rigidbody GameObject_AddRigidbody(GameObject g) { var b = g.AddComponent<Rigidbody>(); if (b != null) Solid(b); return b; }

        // The game ran on Direct3D 9: its screen effects must not pick their Direct3D 11 variants, which were never converted.
        public static int SystemInfo_get_graphicsShaderLevel() { return 30; }
        public static bool SystemInfo_get_supportsComputeShaders() { return false; }

        // The Windows branches are the ones the converted data and the pad layout belong to.
        public static RuntimePlatform Application_get_platform() { return RuntimePlatform.WindowsPlayer; }
        public static void Application_Quit() { Debug.Log("[JazzPort] the game asked to quit; iPhone apps are closed from the app switcher"); }
        public static void Application_set_targetFrameRate(int v) { Application.targetFrameRate = v < 30 ? 60 : v; }
        // The game keeps its save slots (a picture per slot) in StreamingAssets, which an iPhone app may not write to.
        public static string Application_get_streamingAssetsPath()
        {
            string p = Application.persistentDataPath; System.IO.Directory.CreateDirectory(p + "/SaveGameScreens"); return p;
        }
        public static void Application_CaptureScreenshot(string f) { ScreenCapture.CaptureScreenshot(ShotPath(f, Application.persistentDataPath)); }
        public static void Application_CaptureScreenshot(string f, int super) { ScreenCapture.CaptureScreenshot(ShotPath(f, Application.persistentDataPath), super); }
        // On a phone Unity puts the documents folder in front of the name by itself.
        public static string ShotPath(string f, string documents)
        {
#if UNITY_IOS && !UNITY_EDITOR
            const bool phone = true;
#else
            const bool phone = false;
#endif
            return phone ? RelativeTo(f, documents) : f;
        }
        public static string RelativeTo(string f, string dir) { return f.StartsWith(dir + "/", System.StringComparison.Ordinal) ? f.Substring(dir.Length + 1) : f; }
        public static void Graphics_DrawProceduralIndirect(MeshTopology t, ComputeBuffer b, int o) { Graphics.DrawProceduralIndirectNow(t, b, o); }

        // ---- movies: a MovieTexture is now a RenderTexture that JazzMovies fills from a VideoPlayer ----
        public static void MovieTexture_Play(Texture t) { JazzMovies.Play(t); }
        public static void MovieTexture_Stop(Texture t) { JazzMovies.Stop(t); }
        public static bool MovieTexture_get_isPlaying(Texture t) { return JazzMovies.IsPlaying(t); }
        public static float MovieTexture_get_duration(Texture t) { return JazzMovies.Duration(t); }
        public static void MovieTexture_set_loop(Texture t, bool on) { JazzMovies.SetLoop(t, on); }
    }

    // Triangle strip helpers, plain C# so they can be tested without Unity.
    public static class StripTools
    {
        // One degenerate-stitched strip that draws exactly the given triangles with their winding.
        public static int[] FromTriangles(int[] tri)
        {
            var o = new List<int>(tri.Length * 2);
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                if (o.Count > 0) { o.Add(o[o.Count - 1]); o.Add(tri[i]); if ((o.Count & 1) == 1) o.Add(tri[i]); }
                o.Add(tri[i]); o.Add(tri[i + 1]); o.Add(tri[i + 2]);
            }
            return o.ToArray();
        }
        public static int[] ToTriangles(int[] s)
        {
            var o = new List<int>(s.Length * 3);
            for (int i = 0; i + 2 < s.Length; i++)
            {
                int a = s[i], b = s[i + 1], c = s[i + 2];
                if (a == b || b == c || a == c) continue;
                if ((i & 1) == 0) { o.Add(a); o.Add(b); o.Add(c); } else { o.Add(b); o.Add(a); o.Add(c); }
            }
            return o.ToArray();
        }
    }
}
