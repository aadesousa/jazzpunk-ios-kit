static partial class Program
{
    public static readonly string[] GameAssemblies = { "Assembly-CSharp", "Assembly-CSharp-firstpass", "Assembly-UnityScript", "Assembly-UnityScript-firstpass", "ES2", "Elixis", "poly2tri", "SonyNP", "SonyPS4CommonDialog", "SonyPS4SavedGames" };
    static int Main(string[] a)
    {
        switch (a.Length > 0 ? a[0] : "")
        {
            case "calls": Lister.Calls(a[1], a[2..]); return 0;
            case "verify": return Verifier.Load(a[2], a.Skip(4).ToArray()).Check(a[1], a[3] == "game" ? GameAssemblies : a[3] == "patched" ? GameAssemblies.Select(f => Patcher.Rename.GetValueOrDefault(f, f)) : a[3].Split(','), new[] { "UnityEngine" }) > 0 ? 3 : 0;
            case "typecheck": return TypeCheck.Run(a[1], a[2..]);
            case "near": Lister.Near(a[1], a[2..]); return 0; // near <dir> Class.Method:hexoffset... : names used just before that spot
            case "fields": Lister.Fields(a[1], a[2]); return 0; // fields <dir> Class : field names and types
            case "sets": Lister.Sets(a[1], a[2..]); return 0; // sets <dir> Class._field... : methods that write it, and methods that call Class.Method
            case "layout": return Layout.Run(a[1]);
            case "shimcheck": return Patcher.CheckShim(a[1], a[2]);
            case "patch": // patch <Managed dir> <JazzShim.dll> <out dir>
                { Directory.CreateDirectory(a[3]); var p = new Patcher(a[2]); foreach (var f in GameAssemblies) p.Run(a[1], f, a[3]); p.Report(); return 0; }
            case "methods": Lister.Methods(a[1], a[2]); return 0;
        }
        Console.Error.WriteLine("usage: calls <Managed dir> <regex>... | methods <Managed dir> <regex>"); return 1;
    }
}
