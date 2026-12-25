using System.Text.Json; using Mono.Cecil;
// Prints how Unity 4.7 saves each script's fields (names and types from metadata, no method code), for tools/check_values.py.
static class Layout
{
    static readonly HashSet<string> Prim = new() { "Boolean", "Byte", "SByte", "Char", "Int16", "UInt16", "Int32", "UInt32", "Single", "Double", "String", "Int64", "UInt64" };
    static readonly HashSet<string> Native = new() { "Vector2", "Vector3", "Vector4", "Quaternion", "Color", "Color32", "Rect", "Matrix4x4", "LayerMask", "AnimationCurve", "Bounds", "Gradient", "GUIStyle", "RectOffset" };
    static bool IsObj(TypeReference t) { for (var d = Res(t); d != null; d = d.BaseType == null ? null : Res(d.BaseType)) if (d.FullName == "UnityEngine.Object") return true; return false; }
    static TypeDefinition Res(TypeReference t) { try { return t.Resolve(); } catch { return null; } }
    static object Kind(TypeReference t, bool inList, int depth)
    {
        if (t is ArrayType a) return a.Rank == 1 && !inList && Kind(a.ElementType, true, depth) is { } k ? new { list = k } : null;
        if (t is GenericInstanceType g) return !inList && g.ElementType.FullName == "System.Collections.Generic.List`1" && Kind(g.GenericArguments[0], true, depth) is { } k ? new { list = k } : null;
        if (t.IsGenericParameter || t.IsPointer || t.IsByReference) return null;
        if (t.Namespace == "System" && Prim.Contains(t.Name)) return t.Name;
        var d = Res(t); if (d == null) return null;
        if (d.IsEnum) return "Enum:" + d.Fields.First(f => !f.IsStatic).FieldType.Name;
        if (t.Namespace == "UnityEngine" && Native.Contains(t.Name)) return t.Name;
        if (IsObj(t)) return "PPtr";
        if (d.IsAbstract || d.IsInterface || d.HasGenericParameters || !d.IsSerializable) return null;
        var asm = d.Module.Assembly.Name.Name; if (asm is "mscorlib" or "System" or "System.Core") return null;
        return depth > 7 ? null : new { cls = Fields(d, depth + 1) };
    }
    static List<object> Fields(TypeDefinition t, int depth)
    {
        var o = new List<object>(); var chain = new List<TypeDefinition>();
        for (var d = t; d != null && !(d.Namespace == "UnityEngine" || d.FullName is "System.Object" or "System.ValueType"); d = d.BaseType == null ? null : Res(d.BaseType)) chain.Insert(0, d);
        foreach (var d in chain) foreach (var f in d.Fields)
        {
            if (f.IsStatic || f.IsLiteral || f.IsInitOnly || f.IsNotSerialized) continue;
            if (!f.IsPublic && !f.CustomAttributes.Any(c => c.AttributeType.Name == "SerializeField")) continue;
            if (Kind(f.FieldType, false, depth) is { } k) o.Add(new { n = f.Name, k });
        }
        return o;
    }
    public static int Run(string dir)
    {
        var res = new DefaultAssemblyResolver(); res.AddSearchDirectory(dir); var all = new Dictionary<string, object>();
        foreach (var f in Directory.GetFiles(dir, "*.dll"))
        {
            var n = Path.GetFileNameWithoutExtension(f); if (n.StartsWith("System") || n.StartsWith("Mono") || n is "mscorlib" or "UnityEngine") continue;
            var m = ModuleDefinition.ReadModule(f, new ReaderParameters { AssemblyResolver = res });
            foreach (var t in m.Types) if (IsObj(t) && !t.HasGenericParameters) all[n + "|" + t.Namespace + "|" + t.Name] = Fields(t, 0);
        }
        Console.WriteLine(JsonSerializer.Serialize(all, new JsonSerializerOptions { MaxDepth = 256 })); return 0;
    }
}
