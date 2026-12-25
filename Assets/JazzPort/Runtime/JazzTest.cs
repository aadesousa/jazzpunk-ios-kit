// Test driver for the Windows build only: "JazzTest.exe -jazzTest steps.txt" plays a pretend controller and saves pictures, so the game can be
// looked at without a person. Not part of the iPhone app. Steps, one per line:
//   wait 5 | shot name | press 1 0.2 (button bits, seconds) | stick lx ly rx ry seconds | trigger lt rt seconds | scene 3 | quit
//   jit (compile every method of the game) | near Type metres | send Type Method | poke seconds (use everything in the scene once) | find Type
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JazzShim
{
    public partial class JazzTest : MonoBehaviour
    {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, EnumProc p, IntPtr l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        delegate bool EnumProc(IntPtr w, IntPtr l);
        public static bool On; public static PadState Pad = new PadState { connected = true };
        string[] steps; string dir; int errors, warnings, frames; float since;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-jazzTest"); if (i < 0 || i + 1 >= a.Length) return;
            On = true; var t = new GameObject("JazzTest").AddComponent<JazzTest>(); DontDestroyOnLoad(t.gameObject);
            t.steps = File.ReadAllLines(a[i + 1]); t.dir = Path.GetDirectoryName(Path.GetFullPath(a[i + 1]));
            EnumThreadWindows(GetCurrentThreadId(), Aside, IntPtr.Zero);
        }
        [AOT.MonoPInvokeCallback(typeof(EnumProc))]
        static bool Aside(IntPtr w, IntPtr l) { SetWindowPos(w, new IntPtr(1), -5000, 100, 0, 0, 0x11); return true; } // off the screen, behind everything, without taking the focus

        // the steps; "live" goes on reading lines somebody adds to live.txt, until 10 minutes pass without one
        System.Collections.Generic.IEnumerable<string> Lines()
        {
            foreach (var l in steps)
            {
                if (l.Trim() != "live") { yield return l; continue; }
                int n = 0; float last = Time.realtimeSinceStartup; string f = Path.Combine(dir, "live.txt");
                while (Time.realtimeSinceStartup - last < 600f)
                {
                    string[] a = null; try { if (File.Exists(f)) using (var r = new StreamReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) { var t = r.ReadToEnd(); a = t.Substring(0, t.LastIndexOf('\n') + 1).Split('\n'); } } catch (IOException) { }
                    if (a != null && a.Length - 1 > n) { yield return a[n++]; last = Time.realtimeSinceStartup; continue; }
                    yield return "tick";
                }
                yield return "quit";
            }
        }
        IEnumerator Start()
        {
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) errors++; else if (t == LogType.Warning) warnings++; };
            var ci = CultureInfo.InvariantCulture;
            foreach (var line in Lines())
            {
                var p = line.Trim().Split(' '); if (p[0].Length == 0 || p[0][0] == '#') continue;
                Func<int, float> f = n => float.Parse(p[n], ci); float hold = 0f;
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; // as on the phone
                if (p[0] != "tick") Debug.Log("[JazzTest] " + line);
                switch (p[0])
                {
                    case "tick": hold = 0.1f; break;
                    case "done": Debug.Log("[JazzTest] DONE " + p[1]); break;
                    case "wait": hold = f(1); break;
                    case "press": Pad.buttons = int.Parse(p[1]); hold = f(2); break;
                    case "pad": Pad.buttons = int.Parse(p[1]); Pad.lx = f(2); Pad.ly = f(3); Pad.rx = f(4); Pad.ry = f(5); hold = f(6); break;
                    case "point": yield return Point(p[1], p.Length > 2 ? int.Parse(p[2]) : 0); break;
                    case "stick": Pad.lx = f(1); Pad.ly = f(2); Pad.rx = f(3); Pad.ry = f(4); hold = f(5); break;
                    case "trigger": Pad.lt = f(1); Pad.rt = f(2); hold = f(3); break;
                    case "scene": SceneManager.LoadScene(int.Parse(p[1])); break;
                    case "shot":
                        yield return new WaitForEndOfFrame();
                        var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); tex.Apply();
                        File.WriteAllBytes(Path.Combine(dir, p[1] + ".png"), tex.EncodeToPNG()); Destroy(tex);
                        var c = Camera.main;
                        Debug.Log("[JazzTest] picture " + p[1] + ": scene " + SceneManager.GetActiveScene().name + ", " + Camera.allCamerasCount + " cameras, main at " + (c != null ? c.transform.position.ToString() : "none") + ", time scale " + Time.timeScale + ", " + (frames / Mathf.Max(0.01f, since)).ToString("0") + " frames/s, " + errors + " errors, " + warnings + " warnings so far");
                        frames = 0; since = 0f; break;
                    case "light": Light(); break;
                    case "jit": Jit(); break;
                    case "find": foreach (var o in All(p[1])) Debug.Log("[JazzTest] " + p[1] + " on " + PathOf(o.transform) + " at " + o.transform.position + (o.isActiveAndEnabled ? "" : " (off)")); break;
                    case "near": Near(p[1], f(2)); hold = 0.5f; break;
                    case "send": foreach (var o in All(p[1])) if (o.isActiveAndEnabled) { o.SendMessage(p[2], SendMessageOptions.RequireReceiver); break; } break;
                    case "poke":
                        var sc = SceneManager.GetActiveScene().name; int k = 0;
                        foreach (var o in FindObjectsOfType<MonoBehaviour>())
                        {
                            if (o == null || !o.isActiveAndEnabled || o == this) continue; var mi = o.GetType().GetMethod("Activate", Any, null, Type.EmptyTypes, null); if (mi == null) continue;
                            int before = errors; k++; try { mi.Invoke(o, null); } catch (Exception x) { Debug.LogError("[JazzTest] poke " + o.GetType().Name + ": " + (x.InnerException ?? x)); }
                            float e2 = Time.realtimeSinceStartup + f(1); do yield return null; while (Time.realtimeSinceStartup < e2);
                            if (errors > before) Debug.Log("[JazzTest] poke: " + (errors - before) + " errors after " + (o != null ? o.GetType().Name + " on " + PathOf(o.transform) : "an object that is gone now"));
                            if (SceneManager.GetActiveScene().name != sc) { Debug.Log("[JazzTest] poke left " + sc + " for " + SceneManager.GetActiveScene().name); break; }
                        }
                        Debug.Log("[JazzTest] poked " + k + " things in " + sc); break;
                    case "go": yield return Go(line.Trim().Substring(3)); break;
                    case "look": yield return Look(line.Trim().Substring(5)); break;
                    case "use": { var n = line.Trim().Substring(4); yield return Go(n); yield return Look(n); Aim(n); Pad = new PadState { connected = true, buttons = 1 }; hold = 0.15f; break; }
                    case "sail": yield return Sail(int.Parse(p[1]), f(2)); break;
                    case "movies": yield return Movies(); break;
                    case "tp": Put(line.Trim().Substring(3)); hold = 0.6f; break;
                    case "body": BodyState(line.Trim().Substring(5)); break;
                    case "list": List(f(1)); break;
                    case "fields": Fields(line.Trim().Substring(7)); break;
                    case "record": Record(p[1]); break;
                    case "recordend": RecordEnd(); break;
                    case "quit": RecordEnd(); Application.Quit(); break;
                }
                float end = Time.realtimeSinceStartup + hold; do yield return null; while (Time.realtimeSinceStartup < end);
                Pad = new PadState { connected = true };
            }
        }
        void Update() { frames++; since += Time.unscaledDeltaTime; }
        void LateUpdate() { if (rec == null) AudioListener.volume = 0f; else Hear(); Debug.developerConsoleVisible = false; }
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        // movies: plays every movie this level holds for three seconds each and saves a picture from the middle of it
        System.Collections.IEnumerator Movies()
        {
            Resources.LoadAll<RenderTexture>("videos"); foreach (var t in Resources.FindObjectsOfTypeAll<RenderTexture>())
            {
                if (!File.Exists(Path.Combine(Application.streamingAssetsPath, "JazzMovies/" + t.name + ".mp4"))) continue; bool was = JazzMovies.IsPlaying(t); int e = errors; if (!was) JazzMovies.Play(t); yield return new WaitForSecondsRealtime(3f);
                var old = RenderTexture.active; RenderTexture.active = t; var x = new Texture2D(t.width, t.height, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); x.Apply(); RenderTexture.active = old;
                File.WriteAllBytes(Path.Combine(dir, "movie-" + t.name + ".png"), x.EncodeToPNG()); Destroy(x); Debug.Log("[JazzTest] moved: movie " + t.name + " " + t.width + "x" + t.height + ", length " + JazzMovies.Duration(t) + ", " + JazzMovies.State(t) + (was ? ", was running already" : "") + ", new errors " + (errors - e)); if (!was) JazzMovies.Stop(t);
            }
        }
        static System.Collections.Generic.List<MonoBehaviour> All(string type) { var l = new System.Collections.Generic.List<MonoBehaviour>(); foreach (var o in FindObjectsOfType<MonoBehaviour>()) if (o.GetType().Name == type) l.Add(o); if (l.Count == 0) Debug.LogWarning("[JazzTest] no " + type + " here"); return l; }
        static string PathOf(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
        static void Near(string type, float d)
        {
            var l = All(type); var c = Camera.main; if (l.Count == 0 || c == null) return; var o = l[0]; var body = c.GetComponentInParent<CharacterController>(); if (body == null) { Debug.LogWarning("[JazzTest] no walking player"); return; }
            var to = o.transform.position; var from = to + o.transform.forward * d; from.y = to.y + 1f; body.enabled = false; body.transform.position = from;
            var look = to - from; look.y = 0f; if (look.sqrMagnitude > 0f) body.transform.rotation = Quaternion.LookRotation(look); body.enabled = true;
            Debug.Log("[JazzTest] moved in front of " + PathOf(o.transform) + " at " + to);
        }
        static void Jit()
        {
            int n = 0, bad = 0;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var name = a.GetName().Name; if (!name.StartsWith("Jazz") && name != "Boo.Lang" && name != "UnityScript.Lang") continue;
                Type[] ts; try { ts = a.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException x) { ts = x.Types; foreach (var e in x.LoaderExceptions) { bad++; Debug.Log("[JazzTest] jit " + name + ": " + e.Message); } }
                foreach (var t in ts)
                {
                    if (t == null || t.ContainsGenericParameters) continue; var ms = new System.Collections.Generic.List<System.Reflection.MethodBase>(); ms.AddRange(t.GetMethods(Any | System.Reflection.BindingFlags.DeclaredOnly)); ms.AddRange(t.GetConstructors(Any | System.Reflection.BindingFlags.DeclaredOnly));
                    foreach (var m in ms) if (!m.IsAbstract && !m.ContainsGenericParameters && m.GetMethodBody() != null) { n++; try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception x) { bad++; Debug.Log("[JazzTest] jit " + t.FullName + "." + m.Name + ": " + x.GetType().Name + " " + x.Message); } }
                }
            }
            Debug.Log("[JazzTest] jit: " + n + " methods compiled, " + bad + " failed");
        }
        static void Light()
        {
            int lm = 0, all = 0; foreach (var r in FindObjectsOfType<Renderer>()) { all++; if (r.lightmapIndex >= 0 && r.lightmapIndex < 65534) lm++; }
            int real = 0, baked = 0; foreach (var l in FindObjectsOfType<Light>()) if (l.enabled) { if (l.bakingOutput.isBaked) baked++; else real++; }
            var maps = LightmapSettings.lightmaps; int ok = 0; foreach (var m in maps) if (m.lightmapColor != null) ok++;
            Debug.Log("[JazzTest] light: " + maps.Length + " lightmaps (" + ok + " with a picture), " + lm + " of " + all + " renderers use them, " + real + " live lights, " + baked + " baked, ambient " + RenderSettings.ambientLight + " " + RenderSettings.ambientMode + ", fog " + RenderSettings.fog + " " + RenderSettings.fogDensity);
        }
    }
}
#endif
