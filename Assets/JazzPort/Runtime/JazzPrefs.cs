// PlayerPrefs replacement: a text file in the app's Documents folder, so settings and the saves ES2 keeps in PlayerPrefs
// can be backed up and restored with the Files app.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace JazzShim
{
    public class PrefStore
    {
        readonly Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly string path;
        bool mainGood; // only a readable file may become the backup
        public bool Dirty { get; private set; }

        public PrefStore(string file)
        {
            path = file;
            mainGood = Load(path); if (!mainGood) Load(path + ".bak");
        }
        bool Load(string f)
        {
            if (!File.Exists(f)) return false;
            string[] lines = File.ReadAllLines(f, Encoding.UTF8);
            if (lines.Length == 0 || lines[lines.Length - 1] != "#end") return false; // cut off while writing
            d.Clear();
            foreach (var l in lines)
            {
                int i = l.IndexOf('\t');
                if (i > 0 && l[0] != '#') d[Un(l.Substring(0, i))] = Un(l.Substring(i + 1));
            }
            return true;
        }
        public void Save()
        {
            if (!Dirty) return;
            var sb = new StringBuilder("# Jazzpunk settings\n");
            foreach (var kv in d) sb.Append(Esc(kv.Key)).Append('\t').Append(Esc(kv.Value)).Append('\n');
            sb.Append("#end");
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(path) && !mainGood) File.Delete(path);
            else if (File.Exists(path)) { if (File.Exists(path + ".bak")) File.Delete(path + ".bak"); File.Move(path, path + ".bak"); }
            File.Move(tmp, path); mainGood = true;
            Dirty = false;
        }
        // a leading # or an empty key would read as a comment, so keys starting with # are escaped
        static string Esc(string s)
        {
            s = s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");
            return s.StartsWith("#") ? "\\#" + s.Substring(1) : s;
        }
        static string Un(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var b = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\' || i + 1 == s.Length) { b.Append(s[i]); continue; }
                char c = s[++i]; b.Append(c == 'n' ? '\n' : c == 'r' ? '\r' : c == 't' ? '\t' : c);
            }
            return b.ToString();
        }
        public bool Has(string k) { return d.ContainsKey(k); }
        public string Get(string k, string def) { string v; return d.TryGetValue(k, out v) ? v : def; }
        public void Set(string k, string v) { d[k] = v ?? ""; Dirty = true; }
        public void Delete(string k) { if (d.Remove(k)) Dirty = true; }
        public void Clear() { d.Clear(); Dirty = true; }
    }

    public static class JazzPrefs
    {
        static PrefStore store;
        static PrefStore S { get { return store ?? (store = new PrefStore(Path.Combine(UnityEngine.Application.persistentDataPath, "JazzpunkSettings.txt"))); } }

        public static bool HasKey(string k) { return S.Has(k); }
        public static void DeleteKey(string k) { S.Delete(k); }
        public static void DeleteAll() { S.Clear(); }
        public static void Save() { try { S.Save(); } catch (Exception e) { UnityEngine.Debug.LogError("[JazzPort] saving settings failed: " + e); } }
        public static string GetString(string k) { return S.Get(k, ""); }
        public static string GetString(string k, string def) { return S.Get(k, def); }
        public static void SetString(string k, string v) { S.Set(k, v); }
        public static int GetInt(string k) { return GetInt(k, 0); }
        public static int GetInt(string k, int def) { int v; return int.TryParse(S.Get(k, null), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def; }
        public static void SetInt(string k, int v) { S.Set(k, v.ToString(CultureInfo.InvariantCulture)); }
        public static float GetFloat(string k) { return GetFloat(k, 0f); }
        public static float GetFloat(string k, float def) { float v; return float.TryParse(S.Get(k, null), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def; }
        public static void SetFloat(string k, float v) { S.Set(k, v.ToString("R", CultureInfo.InvariantCulture)); }
    }
}
