// Starts the port's own services before the first scene and runs them before every game script.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JazzShim
{
    [DefaultExecutionOrder(-32000)]
    // The race boats' pitch is frozen, but physics now turns a banked body about its own axis, so each bend tipped the nose a little until the boat dug in for good.
    public class LevelBoat : MonoBehaviour
    {
        public static void Attach() { foreach (var n in new[] { "PlayerBoat", "EditorBoat" }) { var g = GameObject.Find("/Tower2/WaveRace/" + n); if (g != null) g.AddComponent<LevelBoat>(); } }
        void FixedUpdate() { var e = transform.eulerAngles; if (Mathf.Abs(Mathf.DeltaAngle(0f, e.x)) > 0.01f) transform.eulerAngles = new Vector3(0f, e.y, e.z); }
    }

    public class JazzRuntime : MonoBehaviour
    {
        static readonly PadState[] pads = new PadState[JazzInput.MaxPads];
        static StreamWriter log;
        static long logged;
        static bool hadPad, waiting, bg;
        static float oldScale = 1f;
        static readonly System.Collections.Generic.HashSet<string> levelLoaded = new System.Collections.Generic.HashSet<string> { "PizzaLaptop", "LoadMenu", "MainMenu", "FOVControl", "LeanTween" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            StartLog();
            Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            var a = Resources.Load<TextAsset>("jazz_axes");
            if (a != null) JazzInput.SetAxes(a.text); else Debug.LogError("[JazzPort] jazz_axes is missing: no controls");
            JazzNative.Start();
#if UNITY_IOS && !UNITY_EDITOR
            // the old HUD was made for monitors of about this height, and it saves a lot of pixels
            if (Screen.height > 1080) Screen.SetResolution(Mathf.RoundToInt(1080f * Screen.width / Screen.height), 1080, true);
#endif
            SceneManager.sceneLoaded += (s, m) => { Debug.Log("[JazzPort] scene " + s.name + " (" + m + ")"); if (s.name == "bachelor_pad_02") LevelBoat.Attach(); JazzNative.AudioPlayback(); JazzRumble.Stop();
                // Unity's own OnLevelWasLoaded call is on its way out; the patcher renamed the game's five handlers to this
                foreach (var b in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>()) if (b.gameObject.activeInHierarchy && levelLoaded.Contains(b.GetType().Name)) b.SendMessage("JazzLevelWasLoaded", s.buildIndex, SendMessageOptions.DontRequireReceiver); };
            var go = new GameObject("JazzRuntime"); DontDestroyOnLoad(go); go.AddComponent<JazzRuntime>();
        }

        static void StartLog()
        {
            try
            {
                string f = Path.Combine(Application.persistentDataPath, "Jazzpunk-log.txt");
                if (File.Exists(f)) File.Copy(f, Path.Combine(Application.persistentDataPath, "Jazzpunk-log-previous.txt"), true);
                log = new StreamWriter(f, false) { AutoFlush = true };
                log.WriteLine("Jazzpunk for iPhone, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", " + SystemInfo.deviceModel + ", " + SystemInfo.operatingSystem + ", " + SystemInfo.graphicsDeviceName + ", " + Screen.width + "x" + Screen.height);
                Application.logMessageReceivedThreaded += Write;
            }
            catch (Exception e) { Debug.LogError("[JazzPort] no log file: " + e.Message); }
        }
        static void Write(string msg, string stack, LogType t)
        {
            lock (pads)
            {
                if (log == null || logged > 4000000) return;
                string l = (t == LogType.Log ? "" : t + ": ") + msg + (t == LogType.Exception || t == LogType.Error ? "\n" + stack : "");
                logged += l.Length;
                try { log.WriteLine(l); } catch (Exception) { log = null; }
            }
        }

        void Update()
        {
            JazzNative.ReadPads(pads);
            JazzInput.Feed(pads, Mathf.Min(Time.unscaledDeltaTime, 0.1f), Time.frameCount);
            JazzCursor.Update(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            JazzRumble.CheckToggle();
            JazzRumble.Update(Time.unscaledDeltaTime);
            bool any = false; foreach (var p in pads) any |= p.connected;
            if (hadPad && !any && !waiting) { waiting = true; oldScale = Time.timeScale; Time.timeScale = 0f; AudioListener.pause = true; JazzMovies.PauseAll(true); }
            if (waiting && any) { waiting = false; Time.timeScale = oldScale; AudioListener.pause = false; JazzMovies.PauseAll(false); }
            hadPad |= any;
        }

        void OnGUI()
        {
            JazzCursor.Draw();
            if (Event.current.type != EventType.Repaint || (hadPad && !waiting)) return;
            GUI.depth = -9999;
            if (waiting) { GUI.color = new Color(0f, 0f, 0f, 0.7f); GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white; }
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height / 18f), alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0f, Screen.height * 0.75f, Screen.width, Screen.height * 0.2f), "Connect a controller to play", st);
        }

        void OnApplicationPause(bool p) { bg = p; if (p) { JazzPrefs.Save(); JazzRumble.Stop(); JazzNative.Haptic(0f, 0f); } else JazzNative.AudioPlayback(); }
        void OnApplicationQuit() { JazzPrefs.Save(); }
    }
}
