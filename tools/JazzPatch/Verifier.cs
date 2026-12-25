using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp; using Microsoft.CodeAnalysis.CSharp.Syntax; using Mono.Cecil;
// Checks every UnityEngine reference in the assemblies against Unity's published reference source (read-only, nothing copied):
// type present? member present with the same parameter types and return type? removed ([Obsolete(..., true)])?
class Verifier
{
    record Mem(string Ret, string[] Params, bool Dead, string Note, bool Static);
    class Typ { public List<string> Bases = new(); public Dictionary<string, List<Mem>> M = new(); public bool Dead, Ctor, Class; public string Note = ""; }
    readonly Dictionary<string, Typ> types = new();

    public static Verifier Load(string cs, params string[] extraDirs)
    {
        var v = new Verifier(); var opt = new CSharpParseOptions(LanguageVersion.Latest, preprocessorSymbols: new[] { "UNITY_IOS", "PLATFORM_IOS", "PLATFORM_IPHONE", "UNITY_2022_3_OR_NEWER", "ENABLE_AUDIO", "ENABLE_MONO", "UNITY_2017_1_OR_NEWER", "ENABLE_UNITYWEBREQUEST" });
        var roots = new[] { "Runtime", "Modules", "ModuleOverrides", "artifacts" }.Select(d => Path.Combine(cs, d)).Concat(extraDirs).Where(Directory.Exists);
        foreach (var f in roots.SelectMany(r => Directory.EnumerateFiles(r, "*.cs", SearchOption.AllDirectories)).Where(f => !f.Contains("/Editor/") && !f.Contains("Editor/Managed") && !f.Contains("/Tests/")))
            v.Walk(CSharpSyntaxTree.ParseText(File.ReadAllText(f), opt).GetRoot(), "");
        foreach (var (n, t) in v.types.ToArray()) if (t.Class && !t.Ctor) v.Add(n, ".ctor", new("void", Array.Empty<string>(), false, "", false)); // a class may be split over files
        return v;
    }
    static (bool, string) Obs(SyntaxList<AttributeListSyntax> l)
    {
        foreach (var a in l.SelectMany(x => x.Attributes).Where(a => a.Name.ToString().Split('.')[^1] is "Obsolete" or "ObsoleteAttribute"))
        { var s = a.ArgumentList?.ToString() ?? ""; return (a.ArgumentList?.Arguments.Count > 1 && a.ArgumentList.Arguments[1].ToString().Contains("true"), s.Length > 170 ? s[..170] : s); }
        return (false, "");
    }
    static string T(TypeSyntax t) => Norm(t?.ToString() ?? "void");
    static readonly Dictionary<string, string> Prim = new() { ["Int32"] = "int", ["Single"] = "float", ["Boolean"] = "bool", ["String"] = "string", ["Object"] = "object", ["Void"] = "void", ["Byte"] = "byte", ["UInt32"] = "uint", ["Double"] = "double", ["Int64"] = "long", ["Char"] = "char", ["UInt64"] = "ulong", ["Int16"] = "short" };
    static string Norm(string s)
    {
        s = System.Text.RegularExpressions.Regex.Replace(s.Replace("?", "").Replace(" ", "").Replace("&", ""), @"`\d+", "").Replace('/', '.');
        var m = System.Text.RegularExpressions.Regex.Matches(s, @"[A-Za-z_][\w.]*|[<>\[\],]");
        return string.Concat(m.Select(x => { var n = x.Value.Split('.')[^1]; return Prim.GetValueOrDefault(n, n); })).Replace("UnityObject", "object").Replace("<T>", "<T>");
    }
    void Walk(SyntaxNode n, string ns, bool dead = false)
    {
        foreach (var c in n.ChildNodes()) switch (c)
        {
            case BaseNamespaceDeclarationSyntax d: Walk(d, ns == "" ? d.Name.ToString() : ns + "." + d.Name); break;
            case DelegateDeclarationSyntax d: Get(ns + "." + d.Identifier + Ar(d.TypeParameterList)); Add(ns + "." + d.Identifier + Ar(d.TypeParameterList), "Invoke", new(T(d.ReturnType), Ps(d.ParameterList), false, "", false)); break;
            case EnumDeclarationSyntax d: { var t = Get(ns + "." + d.Identifier); (t.Dead, t.Note) = Obs(d.AttributeLists); break; }
            case TypeDeclarationSyntax d:
                {
                    var name = ns + "." + d.Identifier + Ar(d.TypeParameterList); var t = Get(name); var (dd, note) = Obs(d.AttributeLists); if (dd) { t.Dead = true; t.Note = note; }
                    if (d.BaseList != null) t.Bases.AddRange(d.BaseList.Types.Select(b => b.Type.ToString())); if (d is StructDeclarationSyntax) Add(name, ".ctor", new("void", Array.Empty<string>(), false, "", false));
                    bool ctor = false;
                    foreach (var m in d.Members)
                    {
                        if (m is ConstructorDeclarationSyntax && !m.Modifiers.Any(k => k.Text == "static")) ctor = true; // even a hidden one means there is no automatic public one
                        var (x, no) = Obs(m.AttributeLists); if (no == "" && m.Modifiers.Any(k => k.Text == "protected") && !m.Modifiers.Any(k => k.Text is "override" or "virtual" or "abstract")) no = "PROTECTED"; if (m is MemberDeclarationSyntax && !(m.Modifiers.Any(k => k.Text is "public" or "protected") || d is InterfaceDeclarationSyntax || m is PropertyDeclarationSyntax { ExplicitInterfaceSpecifier: not null })) { if (m is ConstructorDeclarationSyntax) ctor = true; if (m is TypeDeclarationSyntax or EnumDeclarationSyntax or DelegateDeclarationSyntax) { } continue; }
                        bool st = m.Modifiers.Any(k => k.Text == "static");
                        switch (m)
                        {
                            case MethodDeclarationSyntax q: Add(name, q.Identifier.Text + (q.TypeParameterList != null ? "`" + q.TypeParameterList.Parameters.Count : ""), new(T(q.ReturnType), Ps(q.ParameterList), x, no, st)); break;
                            case ConstructorDeclarationSyntax q: ctor = true; Add(name, ".ctor", new("void", Ps(q.ParameterList), x, no, st)); break;
                            case OperatorDeclarationSyntax q: Add(name, Op(q), new(T(q.ReturnType), Ps(q.ParameterList), x, no, true)); break;
                            case ConversionOperatorDeclarationSyntax q: Add(name, q.ImplicitOrExplicitKeyword.Text == "implicit" ? "op_Implicit" : "op_Explicit", new(T(q.Type), Ps(q.ParameterList), x, no, true)); break;
                            case PropertyDeclarationSyntax q: Add(name, "get_" + q.Identifier, new(T(q.Type), Array.Empty<string>(), x, no, st)); if (q.AccessorList?.Accessors.Any(a => a.Keyword.Text is "set" or "init" && !a.Modifiers.Any()) == true) Add(name, "set_" + q.Identifier, new("void", new[] { T(q.Type) }, x, no, st)); break;
                            case IndexerDeclarationSyntax q: { var p = q.ParameterList.Parameters.Select(z => T(z.Type)).ToArray(); Add(name, "get_Item", new(T(q.Type), p, x, no, st)); Add(name, "set_Item", new("void", p.Append(T(q.Type)).ToArray(), x, no, st)); break; }
                            case FieldDeclarationSyntax q: foreach (var z in q.Declaration.Variables) Add(name, z.Identifier.Text, new(T(q.Declaration.Type), null, x, no, st)); break;
                            case EventFieldDeclarationSyntax q: foreach (var z in q.Declaration.Variables) { Add(name, "add_" + z.Identifier, new("void", new[] { T(q.Declaration.Type) }, x, no, st)); Add(name, "remove_" + z.Identifier, new("void", new[] { T(q.Declaration.Type) }, x, no, st)); } break;
                        }
                    }
                    if (d is ClassDeclarationSyntax) { t.Class = true; t.Ctor |= ctor; } if (false) Add(name, ".ctor", new("void", Array.Empty<string>(), false, "", false));
                    Walk(d, name); break;
                }
        }
    }
    static string Op(OperatorDeclarationSyntax q) => q.OperatorToken.Text switch { "+" => q.ParameterList.Parameters.Count == 1 ? "op_UnaryPlus" : "op_Addition", "-" => q.ParameterList.Parameters.Count == 1 ? "op_UnaryNegation" : "op_Subtraction", "*" => "op_Multiply", "/" => "op_Division", "==" => "op_Equality", "!=" => "op_Inequality", "|" => "op_BitwiseOr", "true" => "op_True", "false" => "op_False", var o => "op" + o };
    static string Ar(TypeParameterListSyntax l) => l == null ? "" : "`" + l.Parameters.Count;
    static string[] Ps(ParameterListSyntax l) => l.Parameters.Select(p => T(p.Type)).ToArray();
    Typ Get(string n) => types.TryGetValue(n, out var t) ? t : types[n] = new();
    void Add(string t, string m, Mem x) { var y = Get(t); if (!y.M.TryGetValue(m, out var l)) y.M[m] = l = new(); l.Add(x); }
    IEnumerable<Typ> Chain(string name, HashSet<string> seen = null)
    {
        seen ??= new(); if (!seen.Add(name) || !types.TryGetValue(name, out var t)) yield break; yield return t;
        foreach (var b in t.Bases)
        {
            var g = b.Contains('<') ? b[..b.IndexOf('<')] + "`" + (b.Count(c => c == ',') + 1) : b; var ns = name;
            while (true) { int i = ns.LastIndexOf('.'); ns = i < 0 ? "" : ns[..i]; var full = ns == "" ? g : ns + "." + g; if (types.ContainsKey(full)) { foreach (var x in Chain(full, seen)) yield return x; break; } if (ns == "") break; }
        }
    }
    public int Check(string dir, IEnumerable<string> files, string[] prefixes)
    {
        int bad = 0, n = 0; var outp = new SortedDictionary<string, SortedSet<string>>();
        void Rep(string kind, string what, string who) { if (!outp.TryGetValue(kind + "\t" + what, out var s)) { outp[kind + "\t" + what] = s = new(); bad++; } s.Add(who); }
        foreach (var f in files)
        {
            var mod = ModuleDefinition.ReadModule(Path.Combine(dir, f + ".dll")); bool Mine(TypeReference t) => prefixes.Any(p => t.GetElementType().FullName.StartsWith(p)) && !(t.Scope is ModuleDefinition);
            foreach (var t in mod.GetTypeReferences().Where(Mine))
            {
                n++; var k = t.FullName.Replace('/', '.'); if (!types.TryGetValue(k, out var y)) Rep("TYPE-ABSENT", k, f); else if (y.Dead) Rep("TYPE-REMOVED", k + "\t" + y.Note, f);
            }
            bool Derives(TypeDefinition t, string b) { for (var x = t; x != null; ) { var bt = x.BaseType; if (bt == null) return false; if (bt.FullName == b) return true; if (types.ContainsKey(bt.FullName) && Chain(bt.FullName).Any()) return Chain(bt.FullName).Contains(types.GetValueOrDefault(b)); x = bt.GetElementType() as TypeDefinition ?? mod.GetType(bt.FullName); } return false; }
            foreach (var t in mod.GetTypes()) foreach (var m in t.Methods.Where(m => m.HasBody)) foreach (var i in m.Body.Instructions) if (i.Operand is MethodReference q && q is not GenericInstanceMethod && q.DeclaringType is not GenericInstanceType && Mine(q.DeclaringType))
            {
                var h = Chain(q.DeclaringType.FullName.Replace('/', '.')).Take(q.Name == ".ctor" ? 1 : 99).SelectMany(y => y.M.GetValueOrDefault(q.Name) ?? new()).Where(x => x.Params != null && x.Params.Length == q.Parameters.Count).ToList();
                if (h.Count > 0 && h.All(x => x.Note == "PROTECTED") && (i.OpCode.Code == Mono.Cecil.Cil.Code.Newobj || !Derives(t, q.DeclaringType.FullName))) Rep("NOT-ACCESSIBLE", q.FullName, f + " " + m.FullName);
            }
            var use = new Dictionary<string, SortedSet<string>>();
            foreach (var t in mod.GetTypes()) foreach (var m in t.Methods.Where(m => m.HasBody)) foreach (var i in m.Body.Instructions) if (i.Operand is MemberReference r and not TypeReference && r.DeclaringType != null && Mine(r.DeclaringType)) { var e = r is GenericInstanceMethod gm ? gm.ElementMethod : r; var key = e.FullName; if (!use.TryGetValue(key, out var s)) { use[key] = s = new(); refs[key] = e; } s.Add(f + ":" + t.FullName + "::" + m.Name); }
            foreach (var (key, who) in use)
            {
                n++; var r = refs[key]; var tn = r.DeclaringType.GetElementType().FullName.Replace('/', '.'); if (!types.ContainsKey(tn)) { foreach (var w in who) Rep("MEMBER-OF-ABSENT-TYPE", key, w); continue; }
                string name = r.Name; string[] ps = null; string ret;
                if (r is MethodReference mr) { ps = mr.Parameters.Select(p => N(p.ParameterType)).ToArray(); ret = N(mr.ReturnType); if (mr.HasGenericParameters) name += "`" + mr.GenericParameters.Count; } else ret = N(((FieldReference)r).FieldType);
                var c = Chain(tn).Take(name == ".ctor" ? 1 : 99).SelectMany(y => y.M.GetValueOrDefault(name) ?? new()).ToList(); bool generic = r.DeclaringType is GenericInstanceType || r is MethodReference { HasGenericParameters: true };
                var hit = c.Where(x => (x.Params == null) == (ps == null) && (ps == null || x.Params.Length == ps.Length && (generic || x.Params.Zip(ps).All(z => Eq(z.First, z.Second)))) && (generic || Eq(x.Ret, ret))).ToList();
                if (types[tn].Dead) foreach (var w in who) Rep("MEMBER-OF-REMOVED-TYPE", key, w);
                else if (hit.Count == 0) foreach (var w in who) Rep(c.Count == 0 ? "MEMBER-ABSENT" : "SIGNATURE-CHANGED", key + (c.Count == 0 ? "" : "\tnow: " + string.Join(" | ", c.Select(x => x.Ret + "(" + string.Join(",", x.Params ?? new[] { "field" }) + ")").Distinct().Take(3))), w);
                else if (hit.All(x => x.Dead)) foreach (var w in who) Rep("MEMBER-REMOVED", key + "\t" + hit[0].Note, w);
                else if (r is MethodReference q2 && q2.Name != ".ctor" && hit.All(x => x.Static == q2.HasThis)) foreach (var w in who) Rep("STATIC-CHANGED", key, w);
            }
        }
        foreach (var o in outp) Console.WriteLine(o.Key + "\tin: " + string.Join(", ", o.Value));
        Console.Error.WriteLine($"checked {n} references, {bad} problems"); return bad;
    }
    readonly Dictionary<string, MemberReference> refs = new();
    static string N(TypeReference t) => Norm(t.FullName);
    static bool Eq(string a, string b) => a == b || a.Replace("params", "") == b;
}
