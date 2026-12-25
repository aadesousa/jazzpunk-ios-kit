// Tests of the logic that needs no Unity. Argument: the folder with the generated jazz_axes.txt (optional).
using System; using System.IO; using System.Linq; using System.Collections.Generic; using UnityEngine; using JazzShim;
static class T
{
    static int bad, n;
    static void Ok(bool c, string what) { n++; if (!c) { bad++; Console.WriteLine("FAIL " + what); } }
    static bool Near(float a, float b, float e = 1e-3f) => MathF.Abs(a - b) <= e;
    static string Tri(int[] t) => string.Join(" ", Enumerable.Range(0, t.Length / 3).Select(i => { var q = new[] { t[i * 3], t[i * 3 + 1], t[i * 3 + 2] }; int k = Array.IndexOf(q, q.Min()); return $"{q[k]},{q[(k + 1) % 3]},{q[(k + 2) % 3]}"; }).OrderBy(x => x));
    static void Frame(params PadState[] p) { JazzInput.Feed(p, 1 / 60f, 0); }
    static int Main(string[] a)
    {
        // strips
        var r = new System.Random(1);
        for (int k = 0; k < 200; k++) { var l = new List<int>(); for (int i = 0; i < k % 17 + 1; i++) { int x = r.Next(50), y = x + 1 + r.Next(50), z = y + 1 + r.Next(50); l.AddRange(r.Next(2) == 0 ? new[] { x, y, z } : new[] { y, x, z }); } Ok(Tri(StripTools.ToTriangles(StripTools.FromTriangles(l.ToArray()))) == Tri(l.ToArray()), "strip round trip " + k); }
        Ok(Tri(StripTools.ToTriangles(new[] { 0, 1, 2, 3 })) == Tri(new[] { 0, 1, 2, 2, 1, 3 }), "strip winding");

        // settings file
        string f = Path.Combine(Path.GetTempPath(), "jazzprefs-test.txt"); foreach (var x in new[] { "", ".bak", ".tmp" }) File.Delete(f + x);
        var s = new PrefStore(f); string nasty = "a\tb\nc\\d\r#é"; s.Set("#key\t1", nasty); s.Set("plain", "#v"); s.Set("empty", ""); s.Save();
        var s2 = new PrefStore(f); Ok(s2.Get("#key\t1", null) == nasty && s2.Get("plain", null) == "#v" && s2.Get("empty", null) == "", "settings round trip");
        s2.Set("plain", "2"); s2.Save(); File.WriteAllText(f, "# Jazzpunk settings\nplain\t3"); Ok(new PrefStore(f).Get("plain", null) == "#v", "cut-off file falls back to the backup");
        File.WriteAllText(f, ""); Ok(new PrefStore(f).Get("plain", null) == "#v", "empty file falls back to the backup");
        var s3 = new PrefStore(f); s3.Set("plain", "4"); s3.Save(); Ok(new PrefStore(f).Get("plain", null) == "4", "saving after a fallback");
        File.WriteAllText(f, "bad"); s3 = new PrefStore(f); Ok(s3.Has("plain"), "a damaged file saved over earlier must not have replaced the good backup");

        // axes
        Ok(AxisDef.Dead(0.1f, 0.19f) == 0 && AxisDef.Dead(1, .19f) == 1 && AxisDef.Dead(-1, .19f) == -1, "dead zone ends");
        Ok(Near(AxisDef.Smooth(0, 1, 3, 3, true, .1f), .3f) && Near(AxisDef.Smooth(.5f, -1, 3, 3, true, .1f), -.3f) && Near(AxisDef.Smooth(.2f, 0, 3, 3, true, .1f), 0), "key smoothing");
        JazzInput.SetAxes("H\tright\tleft\t\t\t3\t0.001\t3\t1\t0\t0\t0\t0\nH\t\t\t\t\t0\t0.19\t1\t0\t0\t2\t0\t0\nV\t\t\t\t\t0\t0.19\t1\t0\t1\t2\t1\t0\nFire\tjoystick button 0\t\t\t\t1000\t0.001\t1000\t0\t0\t0\t0\t0\nMouse X\t\t\t\t\t0\t0\t0.1\t0\t0\t1\t0\t0\nP2\t\t\t\t\t0\t0.1\t1\t0\t0\t2\t0\t2");
        var p0 = new PadState { connected = true, lx = 1, ly = 1, rx = .8f, buttons = PadState.A }; Frame(default(PadState)); Frame(p0);
        Ok(JazzInput.GetAxis("H") == 1 && JazzInput.GetAxis("V") == 1, "left stick, up is forward"); Ok(JazzInput.GetAxis("P2") == 0, "axis bound to pad 2 ignores pad 1");
        Ok(JazzInput.GetAxis("Mouse X") > 0 && JazzInput.GetAxisNoMouse("Mouse X") == 0, "right stick as mouse, but not for the camera");
        Ok(JazzInput.GetButtonDown("Fire") && JazzInput.GetKeyDown(KeyCode.JoystickButton0) && JazzInput.GetKeyDown(KeyCode.Joystick1Button0) && JazzInput.GetKeyDown("joystick 1 button 0") && !JazzInput.GetKey("joystick 2 button 0") && JazzInput.get_anyKeyDown(), "A pressed");
        Frame(p0); Ok(!JazzInput.GetButtonDown("Fire") && JazzInput.GetButton("Fire") && !JazzInput.get_anyKeyDown(), "A held"); Frame(new PadState { connected = true }); Ok(JazzInput.GetButtonUp("Fire") && !JazzInput.GetButton("Fire"), "A released");
        Frame(default, new PadState { connected = true }); var nm = JazzInput.GetJoystickNames(); Ok(nm.Length == 2 && nm[0] == "" && nm[1] == JazzInput.PadName, "pad names keep their slot"); Frame(); Ok(JazzInput.GetJoystickNames().Length == 0, "no pads");
        int pad; Ok(JazzInput.PadButton(KeyCode.Joystick2Button3, out pad) == 3 && pad == 1, "pad 2 key code");
        Ok(new PadState { ly = 1 }.Axis(1) == -1 && new PadState { rt = 1 }.Axis(2) == -1 && new PadState { buttons = PadState.Up }.Axis(6) == 1, "Windows axis signs"); Ok(JazzInput.get_touchCount() == 0 && JazzInput.get_touches().Length == 0, "no touch");
        if (a.Length > 0) { var ax = AxisDef.Parse(File.ReadAllText(Path.Combine(a[0], "jazz_axes.txt"))); Ok(ax.Count > 20, "game axes"); Console.WriteLine(ax.Count + " game axes parsed"); }

        // rumble
        var e = new RumbleEnvelope { large = 1, up = 1, hold = 1, down = 2 }; e.t = .5f; Ok(Near(e.Level(), .5f), "rumble rise"); e.t = 1.5f; Ok(e.Level() == 1, "rumble hold"); e.t = 3; Ok(Near(e.Level(), .5f), "rumble fall"); e.t = 4; Ok(!e.Active, "rumble end");

        // particles
        var q = new LegacyParticleSettings { hasAnimator = true, animateColor = true, force = new Vector3(0, -10, 0), damping = 1, c0 = Color.black, c4 = Color.white, c1 = Color.black, c2 = Color.black, c3 = Color.black };
        var pt = new LegacyParticle { energy = 1, startEnergy = 1, size = 1 }; int steps = 0; while (q.Step(ref pt, .01f) && steps < 500) steps++; Ok(steps is 99 or 100, "particle life " + steps); Ok(Near(pt.velocity.y, -9.9f, .11f) && Near(pt.position.y, -5, .1f), "particle fall"); Ok(pt.color.r > .9f, "particle colour");
        q = new LegacyParticleSettings { hasAnimator = true, damping = .5f, sizeGrow = 1 }; pt = new LegacyParticle { energy = 2, startEnergy = 2, size = 1, velocity = new Vector3(8, 0, 0) }; for (int i = 0; i < 100; i++) q.Step(ref pt, .01f); Ok(Near(pt.velocity.x, 4, .01f) && Near(pt.size, 2, .01f), "damping and growth per second");

        Ok(Compat.RelativeTo("/a/Documents/SaveGameScreens/x.png", "/a/Documents") == "SaveGameScreens/x.png" && Compat.RelativeTo("x.png", "/a/Documents") == "x.png", "screenshot path");
        Ok(JazzAudio.ParseList("a b\r\nc \n\n").SetEquals(new[] { "a b", "c " }), "clip list keeps spaces in names");
        var dy = new DynBox(); JazzDynamic.SetProperty(dy, "N", 3L); JazzDynamic.SetProperty(dy, "f", true); Ok(dy.N == 3 && dy.f && (int)JazzDynamic.GetProperty(dy, "N") == 3, "properties by name");
        // layout and movies
        var g = GUITexture.Place(new Vector3(.5f, .5f, 0), new Vector3(0, 0, 1), new Rect(-32, -32, 64, 64), 1000, 500); Ok(g.x == 468 && g.y == 218 && g.width == 64 && g.height == 64, "centred texture");
        g = GUITexture.Place(new Vector3(.5f, .5f, 0), new Vector3(1, 1, 1), new Rect(0, 0, 0, 0), 1000, 500); Ok(g.x == 0 && g.y == 0 && g.width == 1000 && g.height == 500, "full-screen texture");
        var ix = JazzMovies.ParseIndex("car1\t12.5\r\nbad\nboat\t3\n"); Ok(ix.Count == 2 && ix["car1"] == 12.5f, "movie index");
        Console.WriteLine($"{n} checks, {bad} failed"); return bad > 0 ? 1 : 0;
    }
}
class DynBox { public int N { get; set; } public bool f; }
