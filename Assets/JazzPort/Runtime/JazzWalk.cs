// Second half of the Windows test driver: walks like a player, with the sticks only, and records the sound without playing it.
//   go Name | look Name | use Name (go, look, press A) | tp Name (put the player in front) | list metres | record file | recordend
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace JazzShim
{
    public partial class JazzTest
    {
        static CharacterController Body() { var c = Camera.main; var b = c != null ? c.GetComponentInParent<CharacterController>() : null; if (b == null) { var g = GameObject.Find("/Player"); if (g != null) b = g.GetComponent<CharacterController>(); } return b; }
        // a name, or a path like People/person_1; the nearest switched-on one wins
        static Transform mark;
        static Transform Seek(string n)
        {
            // name@x,z = the one nearest to that place; @x,y,z = the place itself
            Vector3 by = Vector3.zero; bool place = false; int k = n.IndexOf('@');
            if (k >= 0)
            {
                var v = n.Substring(k + 1).Split(','); var ci = System.Globalization.CultureInfo.InvariantCulture; by = new Vector3(float.Parse(v[0], ci), v.Length > 2 ? float.Parse(v[1], ci) : 0f, float.Parse(v[v.Length - 1], ci)); place = true; n = n.Substring(0, k);
                if (n.Length == 0) { if (mark == null) mark = new GameObject("JazzMark").transform; mark.position = by; return mark; }
            }
            Transform best = null; float bd = float.MaxValue; var c = Camera.main; var at = c != null ? c.transform.position : Vector3.zero;
            foreach (var t in FindObjectsOfType<Transform>()) if (t.name == n || PathOf(t).EndsWith("/" + n)) { var o = t.position - (place ? by : at); if (place) o.y = 0f; float d = o.sqrMagnitude; if (d < bd) { bd = d; best = t; } }
            if (best == null) Debug.LogWarning("[JazzTest] nothing called " + n + " here"); return best;
        }
        static Vector3 Middle(Transform t)
        {
            Collider best = null; foreach (var c in t.GetComponentsInChildren<Collider>()) if (c.enabled && (best == null || best.isTrigger && !c.isTrigger)) best = c; if (best != null) return best.bounds.center;
            var r = t.GetComponentInChildren<Renderer>(); return r != null ? r.bounds.center : t.position;
        }
        static float Turn(float e) { float a = Mathf.Abs(e); return a < 0.7f ? 0f : Mathf.Sign(e) * Mathf.Clamp(a / 40f, a < 3f ? 0.3f : 0.42f, 1f); }
        // sticks that turn the view towards a point; true when it is there
        static bool Face(Vector3 p, ref PadState s, bool pitch)
        {
            var c = Camera.main.transform; var d = p - c.position; float yaw = Mathf.DeltaAngle(c.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            float up = pitch ? Mathf.DeltaAngle(-c.eulerAngles.x, Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg) : 0f; s.rx = Turn(yaw); s.ry = Turn(up); return s.rx == 0f && s.ry == 0f;
        }
        static string baked; static NavMeshDataInstance bakedMap; static int agent = -1; static float bakedAt;
        static bool Bake(CharacterController b)
        {
            var sc = SceneManager.GetActiveScene().name; if (baked == sc && Time.realtimeSinceStartup - bakedAt < 20f) return true; if (baked != null) bakedMap.Remove(); var st = agent < 0 ? NavMesh.CreateSettings() : NavMesh.GetSettingsByID(agent); agent = st.agentTypeID;
            st.agentRadius = b.radius * 0.95f; st.agentHeight = b.height * 0.9f; st.agentClimb = Mathf.Min(b.stepOffset + 0.05f, st.agentHeight); st.agentSlope = b.slopeLimit;
            var src = new List<NavMeshBuildSource>(); var box = new Bounds(b.transform.position, new Vector3(260f, 90f, 260f)); NavMeshBuilder.CollectSources(box, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), src);
            src.RemoveAll(x => x.component != null && x.component.transform.IsChildOf(b.transform)); var data = NavMeshBuilder.BuildNavMeshData(st, src, box, Vector3.zero, Quaternion.identity); if (data == null) return false; bakedMap = NavMesh.AddNavMeshData(data); baked = sc; bakedAt = Time.realtimeSinceStartup; return true;
        }
        // point Name|x,y [buttons]: moves the game's drawn hand with the right stick onto a thing, or to a place on the screen (0..1 from the top left), with these buttons held
        IEnumerator Point(string n, int buttons)
        {
            MonoBehaviour hand = null; foreach (var m in FindObjectsOfType<MonoBehaviour>()) if (m.GetType().GetField("_handTexXNum", (System.Reflection.BindingFlags)52) != null) { var on = m.GetType().GetField(m.GetType().Name == "Hand2D" ? "_handModeOnBln" : "_phoneModeBln", (System.Reflection.BindingFlags)52); if (on != null && (bool)on.GetValue(m)) hand = m; }
            if (hand == null) { Debug.Log("[JazzTest] put: no hand on the screen"); yield break; }
            var fx = hand.GetType().GetField("_handTexXNum", (System.Reflection.BindingFlags)52); var fy = hand.GetType().GetField("_handTexYNum", (System.Reflection.BindingFlags)52);
            Vector2 to = Vector2.zero, at = to; Transform t = null; int comma = n.IndexOf(','); var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (comma > 0) to = new Vector2(float.Parse(n.Substring(0, comma), ci) * Screen.width, float.Parse(n.Substring(comma + 1), ci) * Screen.height); else { t = Seek(n); if (t == null) yield break; }
            float end = Time.realtimeSinceStartup + 12f; int still = 0;
            while (Time.realtimeSinceStartup < end && still < 4)
            {
                if (t != null) { Camera top = null; foreach (var c in Camera.allCameras) if ((c.cullingMask & 1 << t.gameObject.layer) != 0 && (top == null || c.depth > top.depth)) { var v = c.WorldToViewportPoint(Middle(t)); if (v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f) top = c; } if (top != null) { var q = top.WorldToScreenPoint(Middle(t)); to = new Vector2(q.x, Screen.height - q.y); } }
                at = new Vector2((int)fx.GetValue(hand), (int)fy.GetValue(hand)); var d = to - at; var s = new PadState { connected = true, buttons = buttons };
                if (d.magnitude < 7f) still++; else { still = 0; s.rx = Mathf.Clamp(d.x / 150f, -1f, 1f); s.ry = Mathf.Clamp(-d.y / 150f, -1f, 1f); if (Mathf.Abs(s.rx) < 0.4f && Mathf.Abs(d.x) > 5f) s.rx = 0.4f * Mathf.Sign(d.x); if (Mathf.Abs(s.ry) < 0.4f && Mathf.Abs(d.y) > 5f) s.ry = -0.4f * Mathf.Sign(d.y); }
                s.lx = s.rx; s.ly = s.ry; Pad = s; yield return null;
            }
            Debug.Log("[JazzTest] put: hand at " + at + " for " + n + " at " + to + (still < 4 ? " (did not get there)" : ""));
        }
        static bool Sees(CharacterController b, Transform t, Vector3 goal)
        {
            var c = Camera.main.transform.position; var d = goal - c; foreach (var h in Physics.RaycastAll(c, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore)) if (!h.transform.IsChildOf(b.transform) && !h.transform.IsChildOf(t) && !t.IsChildOf(h.transform) && h.distance < d.magnitude - 0.35f) return false; return true;
        }
        IEnumerator Go(string n)
        {
            var t = Seek(n); var b = Body(); if (t == null || b == null || Camera.main == null) { Debug.LogWarning("[JazzTest] go " + n + ": " + (t == null ? "no such thing" : "no player")); yield break; }
            float start = Time.realtimeSinceStartup, stuck = 0f, near = 2.1f; var last = b.transform.position; var sc = SceneManager.GetActiveScene().name; int bakes = 0; string how = "out of time";
            var path = new NavMeshPath(); int i = 1, doors = 0; bool fresh = false;
            while (Time.realtimeSinceStartup - start < 75f)
            {
                if (t == null || b == null || Camera.main == null || SceneManager.GetActiveScene().name != sc) { how = "it or the level went away"; break; }
                var goal = Middle(t); var me = b.transform.position; var flat = goal - me; flat.y = 0f; if (flat.magnitude < near && Mathf.Abs(goal.y - Camera.main.transform.position.y) < 3.5f && Sees(b, t, goal)) { how = "arrived"; break; }
                if (flat.magnitude < 3.2f && (stuck > 1.6f || stuck > 0.6f || path.corners.Length > 1 && i >= path.corners.Length) && (stuck > 1.6f || Sees(b, t, goal))) { how = "arrived, as near as it gets,"; break; }
                if (!fresh)
                {
                    fresh = true; i = 1; if (Bake(b)) { var q = new NavMeshQueryFilter { agentTypeID = agent, areaMask = NavMesh.AllAreas }; NavMeshHit h1, h2; if (NavMesh.SamplePosition(me, out h1, 3f, q) && NavMesh.SamplePosition(goal, out h2, 6f, q)) NavMesh.CalculatePath(h1.position, h2.position, q, path); }
                    Debug.Log("[JazzTest] route to " + n + ": " + path.status + ", " + path.corners.Length + " corners, " + flat.magnitude.ToString("0.0") + " m away");
                }
                var w = path.corners.Length > i ? path.corners[i] : goal; var f = w - me; f.y = 0f; if (path.corners.Length > i && f.magnitude < 0.45f) { i++; continue; }
                if (path.corners.Length > 1 && i >= path.corners.Length && path.status != NavMeshPathStatus.PathComplete && flat.magnitude > 6f && doors < 5) { doors++; Pad = new PadState { connected = true }; yield return new WaitForSecondsRealtime(1.2f); bakedAt = -99f; fresh = false; stuck = 0f; continue; } // most doors open by themselves when one stands there
                if (path.corners.Length > 1 && i >= path.corners.Length && path.status != NavMeshPathStatus.PathComplete && flat.magnitude > 6f) { how = "the way there is closed"; break; }
                var s = new PadState { connected = true }; Face(new Vector3(w.x, Camera.main.transform.position.y, w.z), ref s, true); var fw = Camera.main.transform.forward; fw.y = 0f; var dir = f.normalized; fw.Normalize();
                s.ly = Vector3.Dot(dir, fw); s.lx = Vector3.Dot(dir, new Vector3(fw.z, 0f, -fw.x)); Pad = s; yield return null;
                stuck += Time.unscaledDeltaTime; if ((b.transform.position - last).magnitude > 0.5f) { last = b.transform.position; stuck = 0f; }
                if (stuck > 2.5f) { stuck = 0f; if (++bakes > 3) { how = "stuck"; break; } bakedAt = -99f; fresh = false; Pad = new PadState { connected = true, lx = bakes % 2 == 0 ? 1f : -1f }; yield return new WaitForSecondsRealtime(0.4f); }
            }
            Pad = new PadState { connected = true }; if (b != null && t != null) Debug.Log("[JazzTest] go " + n + ": " + how + " after " + (Time.realtimeSinceStartup - start).ToString("0") + " s, " + (Middle(t) - b.transform.position).magnitude.ToString("0.0") + " m from it, at " + b.transform.position);
            else Debug.Log("[JazzTest] go " + n + ": " + how); yield return null;
        }
        IEnumerator Look(string n)
        {
            var t = Seek(n); if (t == null || Camera.main == null) yield break; float start = Time.realtimeSinceStartup; int good = 0;
            while (Time.realtimeSinceStartup - start < 6f && good < 25) { if (t == null || Camera.main == null) break; var s = new PadState { connected = true }; good = Face(Middle(t), ref s, true) ? good + 1 : 0; Pad = s; yield return null; }
            Pad = new PadState { connected = true }; yield return null;
        }
        // body Name: how the thing and its physics stand
        static void BodyState(string n)
        {
            var t = Seek(n); if (t == null) return; var b = t.GetComponentInParent<Rigidbody>(); string s = "[JazzTest] moved: " + PathOf(t) + " at " + t.position + " turned " + t.eulerAngles + " middle " + Middle(t);
            if (b != null) s += "; body on " + b.name + (b.isKinematic ? " held" : " free") + ", speed " + b.velocity + ", spin " + b.angularVelocity + ", centre " + b.worldCenterOfMass + ", limits " + b.constraints + (b.IsSleeping() ? ", asleep" : "");
            var r = t.GetComponent<Renderer>(); if (r != null) s += "; picture " + (r.enabled ? "on" : "off") + (r.isVisible ? ", in view" : ", not in view");
            foreach (var c in t.GetComponentsInChildren<Collider>()) { var m = c as MeshCollider; s += "; " + c.GetType().Name + (c.enabled ? "" : " off") + (c.isTrigger ? " trigger" : "") + (m != null ? m.convex ? " solid" : " hollow" : "") + " " + c.bounds; } Debug.Log(s);
        }
        static void Aim(string n)
        {
            var c = Camera.main; if (c == null) return; RaycastHit h; Debug.Log("[JazzTest] A on " + n + ": looking at " + (Physics.Raycast(c.transform.position, c.transform.forward, out h, 100f) ? PathOf(h.transform) + ", " + h.distance.ToString("0.0") + " m" : "nothing"));
        }
        static void Put(string n)
        {
            var t = Seek(n); var b = Body(); if (t == null || b == null) return; var g = Middle(t);
            for (int k = 0; k < 48; k++)
            {
                var p = g + Quaternion.Euler(0f, k * 45f, 0f) * t.forward * (1.6f + k / 8 * 0.5f); RaycastHit h; if (!Physics.Raycast(p + Vector3.up, Vector3.down, out h, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var c = h.point + Vector3.up * (b.height / 2f + 0.1f) - b.center; if (Physics.CheckCapsule(c + b.center + Vector3.up * (b.height / 2f - b.radius), c + b.center - Vector3.up * (b.height / 2f - b.radius - 0.05f), b.radius * 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                b.enabled = false; b.transform.position = c; b.enabled = true; Debug.Log("[JazzTest] put next to " + PathOf(t) + " at " + c); return;
            }
            Debug.LogWarning("[JazzTest] no free place next to " + n);
        }
        // sail N SECONDS: races the gravy boat round the checkpoints from number N on, backing off when stuck
        static IEnumerator Sail(int k, float secs)
        {
            var b = GameObject.Find("/Tower2/WaveRace/PlayerBoat"); var ed = GameObject.Find("/Tower2/WaveRace/EditorBoat"); if (b == null) { Debug.Log("[JazzTest] nothing to sail"); yield break; }
            float end = Time.time + secs, still = 0f, back = 0f; var was = b.transform.position; int n = 0;
            while (Time.time < end && b != null)
            {
                var c = GameObject.Find("/Tower2/WaveRace/Checkpoints/Check" + k); var d = c.transform.position - b.transform.position; d.y = 0f;
                if (d.magnitude < 3f) { Debug.Log("[JazzTest] moved: checkpoint " + k + " with " + (end - Time.time).ToString("0") + " s left, the other boat at " + (ed != null ? ed.transform.position.ToString("0.0") : "none")); k = k % 22 + 1; n++; continue; }
                var v = b.GetComponent<Rigidbody>().velocity; float vx = d.x - v.x * 0.8f, vz = d.z - v.z * 0.8f, e = Mathf.DeltaAngle(b.transform.eulerAngles.y, Mathf.Atan2(vx, vz) * Mathf.Rad2Deg);
                if ((b.transform.position - was).magnitude > 0.7f) { was = b.transform.position; still = 0f; } else still += Time.deltaTime;
                if (still > 1.8f) { still = 0f; back = 1.2f; }
                back -= Time.deltaTime; Pad.lx = back > 0f ? 0f : Mathf.Clamp(e / 35f, -1f, 1f); Pad.ly = back > 0f ? -1f : Mathf.Abs(e) < 40f ? 1f : v.magnitude < 1.5f ? 0.4f : 0f; yield return null;
            }
            Pad.lx = Pad.ly = 0f; Debug.Log("[JazzTest] moved: sailed past " + n + " checkpoints, next " + k + ", other boat at " + (ed != null ? ed.transform.position.ToString("0.0") : "none"));
        }

        static void Fields(string n) // the current values of every script on an object and its children
        {
            var t = Seek(n); if (t == null) return;
            foreach (var o in t.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (o == null) continue; var b = new System.Text.StringBuilder("[JazzTest] fields: " + PathOf(o.transform) + " " + o.GetType().Name + (o.isActiveAndEnabled ? "" : " OFF"));
                foreach (var i in o.GetType().GetFields(Any)) if (i.FieldType.IsPrimitive || i.FieldType == typeof(string) || i.FieldType == typeof(Vector2) || i.FieldType == typeof(Vector3) || typeof(Object).IsAssignableFrom(i.FieldType)) b.Append(' ').Append(i.Name).Append('=').Append(i.GetValue(o));
                Debug.Log(b.ToString());
            }
        }
        static void List(float r)
        {
            var c = Camera.main; if (c == null) { Debug.LogWarning("[JazzTest] list: no camera"); return; } var l = new List<KeyValuePair<float, string>>();
            foreach (var o in FindObjectsOfType<MonoBehaviour>())
            {
                if (o == null || !o.isActiveAndEnabled || o.GetType().GetMethod("Activate", Any, null, System.Type.EmptyTypes, null) == null) continue; var k = o.GetComponent<Collider>(); if (k == null || !k.enabled) continue;
                float d = (Middle(o.transform) - c.transform.position).magnitude; if (d <= r) l.Add(new KeyValuePair<float, string>(d, o.GetType().Name + " " + PathOf(o.transform)));
            }
            l.Sort((a, b) => a.Key.CompareTo(b.Key)); foreach (var e in l) Debug.Log("[JazzTest] here: " + e.Key.ToString("0.0") + " m " + e.Value);
            foreach (var m in FindObjectsOfType<TextMesh>()) if (m.text.Length > 1 && m.GetComponent<Renderer>() != null && m.GetComponent<Renderer>().isVisible) Debug.Log("[JazzTest] text: " + m.text.Replace("\n", " / "));
        }
        // ---- the sound, taken before it reaches the speakers ----
        FileStream rec; double recTime, recDone; float recTop, recSum; long recN; int recLoud;
        void Record(string n)
        {
            RecordEnd(); if (!AudioRenderer.Start()) { Debug.LogWarning("[JazzTest] sound can not be recorded here"); return; }
            AudioListener.volume = 1f; rec = new FileStream(Path.Combine(dir, n + ".wav"), FileMode.Create); rec.Write(new byte[44], 0, 44); recTime = Time.realtimeSinceStartupAsDouble; recDone = 0; recTop = recSum = 0f; recN = recLoud = 0;
        }
        static int Channels() { return AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : AudioSettings.speakerMode == AudioSpeakerMode.Stereo ? 2 : AudioSettings.speakerMode == AudioSpeakerMode.Mode5point1 ? 6 : AudioSettings.speakerMode == AudioSpeakerMode.Mode7point1 ? 8 : AudioSettings.speakerMode == AudioSpeakerMode.Quad ? 4 : 2; }
        void Hear()
        {
            int len, num; AudioSettings.GetDSPBufferSize(out len, out num); int ch = Channels(); double now = Time.realtimeSinceStartupAsDouble - recTime; if (now - recDone > 1.0) recDone = now - 1.0; int want = (int)((now - recDone) * AudioSettings.outputSampleRate); if (want <= 0) return; recDone += want / (double)AudioSettings.outputSampleRate;
            using (var a = new NativeArray<float>(want * ch, Allocator.Temp)) { if (!AudioRenderer.Render(a)) return; var o = new byte[a.Length * 2]; for (int i = 0; i < a.Length; i++) { float v = a[i], q = Mathf.Abs(v); if (q > recTop) recTop = q; if (q >= 1f) recLoud++; recSum += v * v; short z = (short)(Mathf.Clamp(v, -1f, 1f) * 32767f); o[2 * i] = (byte)z; o[2 * i + 1] = (byte)(z >> 8); } recN += a.Length; rec.Write(o, 0, o.Length); }
        }
        void RecordEnd()
        {
            if (rec == null) return; int ch = Channels(), rate = AudioSettings.outputSampleRate; int n = (int)rec.Length - 44; var w = new BinaryWriter(rec); rec.Position = 0; w.Write(0x46464952); w.Write(n + 36); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16); w.Write(0x61746164); w.Write(n); w.Close(); rec = null; AudioListener.volume = 0f; AudioRenderer.Stop();
            Debug.Log("[JazzTest] sound: " + (recN / ch / (double)rate).ToString("0.0") + " s, " + ch + " channels, loudest " + recTop.ToString("0.00") + ", average " + Mathf.Sqrt(recSum / Mathf.Max(1, recN)).ToString("0.000") + ", " + recLoud + " samples too loud");
        }
    }
}
#endif
