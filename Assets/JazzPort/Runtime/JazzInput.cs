// UnityEngine.Input replacement. The game already knows how to play on a Windows Xbox pad (menus included), so the iPhone's
// controller is presented as exactly that pad: same name, button numbers and axis numbers. No touch input is ever produced.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JazzShim
{
    public struct PadState
    {
        public bool connected;
        public float lx, ly, rx, ry, lt, rt; // sticks up/right = +1
        public int buttons;                  // bit n = Windows Xbox button n; bits 10..13 = d-pad up, down, left, right
        public const int A = 1, B = 2, X = 4, Y = 8, LB = 16, RB = 32, View = 64, Menu = 128, LS = 256, RS = 512, Up = 1024, Down = 2048, Left = 4096, Right = 8192;

        // Axis numbering of the Windows Xbox 360 driver as Unity shows it (0-based). Stick Y is positive downwards.
        public float Axis(int i)
        {
            switch (i)
            {
                case 0: return lx; case 1: return -ly; case 2: return lt - rt; case 3: return rx; case 4: return -ry;
                case 5: return ((buttons & Right) != 0 ? 1f : 0f) - ((buttons & Left) != 0 ? 1f : 0f);
                case 6: return ((buttons & Up) != 0 ? 1f : 0f) - ((buttons & Down) != 0 ? 1f : 0f);
                case 8: return lt; case 9: return rt; default: return 0f;
            }
        }
    }

    // One row of the game's input settings.
    public class AxisDef
    {
        public string name; public string[] pos, neg; public float gravity, dead, sens; public bool snap, invert; public int type, axis, joy;
        public float value;

        public static List<AxisDef> Parse(string text)
        {
            var l = new List<AxisDef>(); var c = CultureInfo.InvariantCulture;
            foreach (var line in text.Split('\n'))
            {
                var f = line.TrimEnd('\r').Split('\t'); if (f.Length != 13) continue;
                l.Add(new AxisDef { name = f[0], pos = new[] { f[1], f[3] }, neg = new[] { f[2], f[4] }, gravity = float.Parse(f[5], c), dead = float.Parse(f[6], c), sens = float.Parse(f[7], c),
                    snap = f[8] == "1", invert = f[9] == "1", type = int.Parse(f[10], c), axis = int.Parse(f[11], c), joy = int.Parse(f[12], c) });
            }
            return l;
        }
        public static float Smooth(float value, float target, float gravity, float sens, bool snap, float dt)
        {
            if (snap && target != 0f && value != 0f && Mathf.Sign(target) != Mathf.Sign(value)) value = 0f;
            return Mathf.MoveTowards(value, target, (target == 0f ? gravity : sens) * dt);
        }
        public static float Dead(float v, float dead)
        {
            float a = Mathf.Abs(v); return a < dead ? 0f : Mathf.Sign(v) * Mathf.Min(1f, (a - dead) / (1f - dead));
        }
    }

    public static class JazzInput
    {
        public const int MaxPads = 4;
        public const string PadName = "Controller (XBOX 360 For Windows)";
        static readonly PadState[] now = new PadState[MaxPads], before = new PadState[MaxPads];
        static List<AxisDef> axes = new List<AxisDef>();
        static readonly Dictionary<string, List<AxisDef>> byName = new Dictionary<string, List<AxisDef>>();
        static int frame = -1;
        // 0..1 per second of full stick; the old mouse axes were pixels * 0.1 per frame
        public static float mouseFeel = 9f;

        public static void SetAxes(string text)
        {
            axes = AxisDef.Parse(text); byName.Clear();
            foreach (var a in axes) { List<AxisDef> l; if (!byName.TryGetValue(a.name, out l)) byName[a.name] = l = new List<AxisDef>(); l.Add(a); }
        }

        // Called once per frame before any game script (JazzRuntime), with the pad states just read.
        public static void Feed(PadState[] pads, float dt, int frameNo)
        {
            frame = frameNo;
            for (int i = 0; i < MaxPads; i++) { before[i] = now[i]; now[i] = i < pads.Length ? pads[i] : new PadState(); }
            foreach (var a in axes) if (a.type == 0) a.value = AxisDef.Smooth(a.value, Digital(a), a.gravity, a.sens, a.snap, dt);
        }
        public static PadState Pad(int i) { return now[i]; }
        public static bool PadPressed(int i, int bit) { return (now[i].buttons & bit) != 0 && (before[i].buttons & bit) == 0; }

        static float Digital(AxisDef a)
        {
            float v = 0f;
            foreach (var k in a.pos) if (k.Length > 0 && GetKey(k)) { v += 1f; break; }
            foreach (var k in a.neg) if (k.Length > 0 && GetKey(k)) { v -= 1f; break; }
            return a.invert ? -v : v;
        }
        static float Analog(AxisDef a, bool mouse)
        {
            if (a.type == 1)
            {
                if (!mouse) return 0f;
                // scenes that only ever listened to the mouse are steered with the right stick
                float m = a.axis == 0 ? Shape(now[0].rx) : a.axis == 1 ? Shape(now[0].ry) : 0f;
                return m * mouseFeel * a.sens * (a.invert ? -1f : 1f);
            }
            if (a.type != 2) return 0f;
            float best = 0f;
            for (int i = 0; i < MaxPads; i++)
            {
                if (a.joy != 0 && a.joy != i + 1 || !now[i].connected) continue;
                float v = AxisDef.Dead(now[i].Axis(a.axis), a.dead) * a.sens; if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
            }
            return a.invert ? -best : best;
        }
        static float Shape(float v) { v = AxisDef.Dead(v, 0.12f); return v * Mathf.Abs(v); }

        static float Sum(string name, bool raw, bool mouse)
        {
            List<AxisDef> l; if (!byName.TryGetValue(name, out l)) { Missing(name); return 0f; }
            float best = 0f;
            foreach (var a in l) { float v = a.type == 0 ? (raw ? Digital(a) : a.value) : Analog(a, mouse); if (Mathf.Abs(v) > Mathf.Abs(best)) best = v; }
            return best;
        }
        static readonly HashSet<string> told = new HashSet<string>();
        static void Missing(string n) { if (told.Add(n)) Debug.LogWarning("[JazzPort] unknown input axis " + n); }

        public static float GetAxis(string n) { return Sum(n, false, true); }
        public static float GetAxisRaw(string n) { return Sum(n, true, true); }
        // For the first-person camera, which reads the right stick itself: its mouse axes must stay silent.
        public static float GetAxisNoMouse(string n) { return Sum(n, false, false); }

        // Buttons are the button rows of the same table.
        static bool AnyButton(string n, Func<string, bool> f)
        {
            List<AxisDef> l; if (!byName.TryGetValue(n, out l)) { Missing(n); return false; }
            foreach (var a in l) if (a.type == 0) foreach (var k in a.pos) if (k.Length > 0 && f(k)) return true;
            return false;
        }
        static readonly Func<string, bool> held = GetKey, down = GetKeyDown, up = GetKeyUp;
        public static bool GetButton(string n) { return AnyButton(n, held); }
        public static bool GetButtonDown(string n) { return AnyButton(n, down); }
        public static bool GetButtonUp(string n) { return AnyButton(n, up); }

        // ---- keys. Joystick keys come from the pad, everything else from a hardware keyboard if there is one. ----
        // returns -1 when the key is not a pad button; pad -1 means "any"
        public static int PadButton(KeyCode k, out int pad)
        {
            int c = (int)k; pad = -1;
            if (c < 330 || c > 509) return -1;
            c -= 330; if (c < 20) return c;
            pad = c / 20 - 1; return pad < MaxPads ? c % 20 : 99;
        }
        public static int PadButton(string k, out int pad)
        {
            pad = -1; if (!k.StartsWith("joystick", StringComparison.OrdinalIgnoreCase)) return -1;
            var p = k.Split(' '); int n, b;
            if (p.Length == 3 && int.TryParse(p[2], out b)) return b;
            if (p.Length == 4 && int.TryParse(p[1], out n) && int.TryParse(p[3], out b)) { pad = n - 1; return pad < MaxPads ? b : 99; }
            return -1;
        }
        static bool Bit(PadState[] s, int pad, int b)
        {
            if (b > 9) return false;
            if (pad >= 0) return (s[pad].buttons >> b & 1) != 0;
            for (int i = 0; i < MaxPads; i++) if ((s[i].buttons >> b & 1) != 0) return true;
            return false;
        }
        public static bool GetKey(KeyCode k) { int p, b = PadButton(k, out p); if (b >= 0) return Bit(now, p, b); int m = Mouse(k); return m >= 0 ? GetMouseButton(m) : Input.GetKey(k); }
        public static bool GetKeyDown(KeyCode k) { int p, b = PadButton(k, out p); if (b >= 0) return Bit(now, p, b) && !Bit(before, p, b); int m = Mouse(k); return m >= 0 ? GetMouseButtonDown(m) : Input.GetKeyDown(k); }
        public static bool GetKeyUp(KeyCode k) { int p, b = PadButton(k, out p); if (b >= 0) return !Bit(now, p, b) && Bit(before, p, b); int m = Mouse(k); return m >= 0 ? GetMouseButtonUp(m) : Input.GetKeyUp(k); }
        public static bool GetKey(string k) { int p, b = PadButton(k, out p); if (b >= 0) return Bit(now, p, b); int m = Mouse(k); return m >= 0 ? GetMouseButton(m) : Input.GetKey(k); }
        public static bool GetKeyDown(string k) { int p, b = PadButton(k, out p); if (b >= 0) return Bit(now, p, b) && !Bit(before, p, b); int m = Mouse(k); return m >= 0 ? GetMouseButtonDown(m) : Input.GetKeyDown(k); }
        public static bool GetKeyUp(string k) { int p, b = PadButton(k, out p); if (b >= 0) return !Bit(now, p, b) && Bit(before, p, b); int m = Mouse(k); return m >= 0 ? GetMouseButtonUp(m) : Input.GetKeyUp(k); }
        static int Mouse(KeyCode k) { int c = (int)k - (int)KeyCode.Mouse0; return c >= 0 && c <= 6 ? c : -1; }
        static int Mouse(string k) { int b; return k.StartsWith("mouse ", StringComparison.OrdinalIgnoreCase) && int.TryParse(k.Substring(6), out b) ? b : -1; }
        public static bool get_anyKeyDown()
        {
            for (int i = 0; i < MaxPads; i++) if ((now[i].buttons & 1023 & ~before[i].buttons) != 0) return true;
            return JazzCursor.Click || Input.anyKeyDown && Input.touchCount == 0;
        }

        // ---- mouse: the virtual cursor. Only the left button exists, and only while the player is using the cursor. ----
        public static Vector3 get_mousePosition() { return JazzCursor.Position; }
        public static bool GetMouseButton(int b) { return b == 0 && JazzCursor.Held; }
        public static bool GetMouseButtonDown(int b) { return b == 0 && JazzCursor.Click; }
        public static bool GetMouseButtonUp(int b) { return b == 0 && JazzCursor.Release; }

        // Removed pads keep an empty slot, as on Windows, so pad 2 stays pad 2.
        public static string[] GetJoystickNames()
        {
            int n = 0; for (int i = 0; i < MaxPads; i++) if (now[i].connected) n = i + 1;
            var r = new string[n]; for (int i = 0; i < n; i++) r[i] = now[i].connected ? PadName : "";
            return r;
        }
        public static void ResetInputAxes() { foreach (var a in axes) a.value = 0f; for (int i = 0; i < MaxPads; i++) before[i] = now[i]; }

        // ---- no touch, ever ----
        public static int get_touchCount() { return 0; }
        public static Touch[] get_touches() { return new Touch[0]; }
        public static Touch GetTouch(int i) { return new Touch(); }
    }

    public static class JazzScreen
    {
        static bool showCursor = true, locked;
        public static bool get_showCursor() { return showCursor; }
        public static void set_showCursor(bool v) { showCursor = v; }
        public static bool get_lockCursor() { return locked; }
        public static void set_lockCursor(bool v) { locked = v; if (v) JazzCursor.Rest(); }
        public static bool get_fullScreen() { return true; }
        public static void set_fullScreen(bool v) { }
        public static void SetResolution(int w, int h, bool full) { }
        // The options menu steps through this list; one entry keeps the iPhone's own size.
        public static Resolution[] get_resolutions() { return new[] { get_currentResolution() }; }
        public static Resolution get_currentResolution() { var r = Screen.currentResolution; r.width = Screen.width; r.height = Screen.height; return r; }
    }
}
