// Mouse pointer driven by the right stick (A clicks), for the few scenes and menus that were made for a mouse.
// It appears when the right stick moves while the game shows its pointer, and goes away again as soon as the
// d-pad or left stick is used, so it never fights with the game's own controller menus.
using UnityEngine;

namespace JazzShim
{
    public static class JazzCursor
    {
        static Vector2 pos = new Vector2(-1000f, -1000f);
        static bool active;
        static int heldFor; // frames, 1 = pressed this frame, -1 = released this frame
        static GameObject hover, pressed;
        static Texture2D arrow;
        public static Vector3 Position
        {
            get
            {
                if (JazzScreen.get_lockCursor()) return new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
                return active || !JazzScreen.get_showCursor() ? new Vector3(pos.x, pos.y, 0f) : new Vector3(-1000f, -1000f, 0f);
            }
        }
        public static bool Held { get { return heldFor > 0; } }
        public static bool Click { get { return heldFor == 1; } }
        public static bool Release { get { return heldFor == -1; } }
        public static bool Visible { get { return active && JazzScreen.get_showCursor() && !JazzScreen.get_lockCursor(); } }
        public static void Rest() { active = false; heldFor = 0; pos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f); }

        public static void Update(float dt)
        {
            PadState p = JazzInput.Pad(0);
            float x = AxisDef.Dead(p.rx, 0.15f), y = AxisDef.Dead(p.ry, 0.15f), h = Screen.height;
            if (pos.x < -500f) pos = new Vector2(Screen.width * 0.5f, h * 0.5f);
            if (JazzScreen.get_lockCursor()) { active = false; }
            else
            {
                if (x != 0f || y != 0f) active = true;
                else if (Mathf.Abs(p.lx) > 0.5f || Mathf.Abs(p.ly) > 0.5f || (p.buttons & (PadState.Up | PadState.Down | PadState.Left | PadState.Right)) != 0) active = false;
                float speed = h * (0.35f + 1.1f * (x * x + y * y)) * dt; // slow for small targets, a full screen per second at the edge
                pos.x = Mathf.Clamp(pos.x + x * speed, 0f, Screen.width - 1f); pos.y = Mathf.Clamp(pos.y + y * speed, 0f, h - 1f);
            }
            bool a = (p.buttons & PadState.A) != 0;
            if (Visible && a) heldFor = heldFor > 0 ? heldFor + 1 : JazzInput.PadPressed(0, PadState.A) ? 1 : 0;
            else heldFor = heldFor > 0 ? -1 : 0;
            Messages();
        }

        // Unity sends OnMouseDown and friends only for a real mouse.
        static void Messages()
        {
            GameObject g = null; Camera c = Camera.main;
            if (Visible && c != null)
            {
                RaycastHit hit;
                if (Physics.Raycast(c.ScreenPointToRay(Position), out hit, Mathf.Infinity, c.cullingMask & c.eventMask)) g = hit.collider.gameObject;
            }
            if (g != hover) { Send(hover, "OnMouseExit"); hover = g; Send(hover, "OnMouseEnter"); }
            Send(hover, "OnMouseOver");
            if (Click) { pressed = hover; Send(pressed, "OnMouseDown"); }
            if (Held && !Click) Send(pressed, "OnMouseDrag");
            if (Release) { Send(pressed, "OnMouseUp"); if (pressed != null && pressed == hover) Send(pressed, "OnMouseUpAsButton"); pressed = null; }
        }
        static void Send(GameObject g, string m) { if (g != null) g.SendMessage(m, SendMessageOptions.DontRequireReceiver); }

        // ---- GUI.Button and sliders look at Unity's own mouse, so the patched calls come here ----
        static int usedFrame = -1;
        public static bool TakeClick(Rect r)
        {
            if (!Click || !Visible || usedFrame == Time.frameCount || Event.current == null || Event.current.type != EventType.Repaint) return false;
            Vector2 g = GUIUtility.ScreenToGUIPoint(new Vector2(pos.x, Screen.height - pos.y));
            if (!r.Contains(g)) return false;
            usedFrame = Time.frameCount; return true;
        }
        public static bool GUI_Button(Rect r, string t) { return GUI.Button(r, t) | TakeClick(r); }
        public static bool GUI_Button(Rect r, Texture t) { return GUI.Button(r, t) | TakeClick(r); }
        public static bool GUI_Button(Rect r, GUIContent t) { return GUI.Button(r, t) | TakeClick(r); }
        public static bool GUI_Button(Rect r, string t, GUIStyle s) { return GUI.Button(r, t, s) | TakeClick(r); }
        public static bool GUI_Button(Rect r, Texture t, GUIStyle s) { return GUI.Button(r, t, s) | TakeClick(r); }
        public static bool GUI_Button(Rect r, GUIContent t, GUIStyle s) { return GUI.Button(r, t, s) | TakeClick(r); }
        public static float GUI_HorizontalSlider(Rect r, float v, float a, float b) { return Drag(r, GUI.HorizontalSlider(r, v, a, b), a, b); }
        public static float GUI_HorizontalSlider(Rect r, float v, float a, float b, GUIStyle s, GUIStyle t) { return Drag(r, GUI.HorizontalSlider(r, v, a, b, s, t), a, b); }
        static float Drag(Rect r, float v, float a, float b)
        {
            if (!Held || !Visible || Event.current == null || Event.current.type != EventType.Repaint) return v;
            Vector2 g = GUIUtility.ScreenToGUIPoint(new Vector2(pos.x, Screen.height - pos.y));
            return r.Contains(g) ? a + (b - a) * Mathf.Clamp01((g.x - r.x) / r.width) : v;
        }

        public static void Draw()
        {
            if (!Visible || Event.current.type != EventType.Repaint) return;
            if (arrow == null) arrow = MakeArrow();
            float s = Screen.height / 24f;
            GUI.depth = -10000; GUI.color = Color.white;
            GUI.DrawTexture(new Rect(pos.x, Screen.height - pos.y, s, s), arrow);
        }
        static Texture2D MakeArrow()
        {
            const int n = 32; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int d = n - 1 - y; bool inside = x <= d * 0.62f && d < 30, edge = inside && (x < 2 || x > d * 0.62f - 2.5f || d > 27);
                t.SetPixel(x, y, edge ? Color.black : inside ? Color.white : Color.clear);
            }
            t.Apply(); return t;
        }
    }
}
