// The Windows build still calls PSUtils.Rumble with motor strengths but the call to the motors was compiled out.
// The patcher adds these calls at the start of those methods; the result plays as phone vibration.
using UnityEngine;

namespace JazzShim
{
    // Envelope maths, testable without Unity objects.
    public struct RumbleEnvelope
    {
        public float large, small, up, hold, down, t;
        public bool Active { get { return t < up + hold + down && (large > 0f || small > 0f); } }
        public float Level()
        {
            if (t < up) return up > 0f ? t / up : 1f;
            if (t < up + hold) return 1f;
            return down > 0f ? Mathf.Clamp01(1f - (t - up - hold) / down) : 0f;
        }
    }

    public static class JazzRumble
    {
        public const string Key = "useVibration";
        static RumbleEnvelope e;
        static float sentL = -1f, sentS = -1f;

        public static bool Enabled { get { return JazzPrefs.GetInt(Key, 1) != 0; } set { JazzPrefs.SetInt(Key, value ? 1 : 0); JazzPrefs.Save(); if (!value) Stop(); } }

        // strengths are the PlayStation's 0..255; without a time the game stops the motors itself, the limit is only a safety net
        public static void Rumble(int large, int small, float time) { Set(large, small, 0f, time, 0.05f); }
        public static void RumblePad(int large, int small, float time, int pad) { Set(large, small, 0f, time > 0f ? time : 10f, 0.05f); }
        public static void RumbleTo(int large, int small, float up, float hold, float down) { Set(large, small, up, hold, down); }
        static void Set(int l, int s, float up, float hold, float down)
        {
            e = new RumbleEnvelope { large = Mathf.Clamp01(l / 255f), small = Mathf.Clamp01(s / 255f), up = Mathf.Max(0f, up), hold = Mathf.Max(0f, hold), down = Mathf.Max(0f, down) };
        }
        public static void Stop() { e = new RumbleEnvelope(); }
        public static void StopPad(int pad) { Stop(); }

        public static void Update(float dt)
        {
            float l = 0f, s = 0f;
            if (e.Active && Enabled && Time.timeScale > 0f) { float v = e.Level(); l = e.large * v; s = e.small * v; }
            e.t += dt;
            if (Mathf.Abs(l - sentL) > 0.01f || Mathf.Abs(s - sentS) > 0.01f || (l == 0f && s == 0f && (sentL != 0f || sentS != 0f))) { sentL = l; sentS = s; JazzNative.Haptic(l, s); }
        }

        // Shown under the game's controls menu, which the Windows build draws without its vibration row.
        public static void DrawToggle()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            menuFrame = Time.frameCount;
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height / 26f), alignment = TextAnchor.LowerLeft };
            GUI.Label(new Rect(Screen.height * 0.14f, 0f, Screen.width, Screen.height * 0.95f), "Y   Vibration: " + (Enabled ? "On" : "Off"), st);
        }
        static int menuFrame = -10;
        public static void CheckToggle()
        {
            if (Time.frameCount - menuFrame > 2 || !JazzInput.PadPressed(0, PadState.Y)) return;
            Enabled = !Enabled; if (Enabled) Set(160, 160, 0f, 0.3f, 0.1f);
        }
    }
}
