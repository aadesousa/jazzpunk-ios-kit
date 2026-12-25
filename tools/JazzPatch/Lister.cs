using Mono.Cecil; using Mono.Cecil.Cil;
// Call lists only: who calls what, never method bodies.
static class Lister
{
    public static void Calls(string dir, string[] patterns)
    {
        var rx = patterns.Select(p => new System.Text.RegularExpressions.Regex(p)).ToArray();
        foreach (var f in Program.GameAssemblies)
        {
            var asm = AssemblyDefinition.ReadAssembly(Path.Combine(dir, f + ".dll"));
            var hits = new SortedDictionary<string, SortedDictionary<string, int>>();
            foreach (var t in asm.MainModule.GetTypes()) foreach (var m in t.Methods.Where(m => m.HasBody)) foreach (var i in m.Body.Instructions)
            {
                string n = i.Operand switch { MethodReference r => r.DeclaringType.FullName + "::" + r.Name, FieldReference r => r.DeclaringType.FullName + "::" + r.Name, TypeReference r => "[" + i.OpCode.Name + "] " + r.FullName, _ => null };
                if (n == null || !rx.Any(r => r.IsMatch(n))) continue;
                if (!hits.TryGetValue(n, out var d)) hits[n] = d = new();
                var k = t.FullName + "::" + m.Name; d[k] = d.GetValueOrDefault(k) + 1;
            }
            foreach (var h in hits) Console.WriteLine($"{f}\t{h.Key}\t{string.Join(", ", h.Value.Select(v => v.Value > 1 ? $"{v.Key} x{v.Value}" : v.Key))}");
        }
    }
    public static void Methods(string dir, string pattern)
    {
        var rx = new System.Text.RegularExpressions.Regex(pattern);
        foreach (var f in Program.GameAssemblies) foreach (var t in AssemblyDefinition.ReadAssembly(Path.Combine(dir, f + ".dll")).MainModule.GetTypes()) foreach (var m in t.Methods)
            if (rx.IsMatch(t.FullName + "::" + m.Name)) Console.WriteLine($"{f}\t{m.FullName}\til={(m.HasBody ? m.Body.CodeSize : 0)}\tparams={string.Join(",", m.Parameters.Select(q => q.ParameterType.Name + " " + q.Name))}\tstr={(m.HasBody ? string.Join("|", m.Body.Instructions.Select(i => i.Operand).OfType<string>().Distinct().Take(12)) : "")}\tcalls={(m.HasBody ? string.Join(",", m.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>().Select(r => r.DeclaringType.Name + "." + r.Name).Distinct().Take(12)) : "")}");
    }
    public static void Near(string dir, string[] spots)
    {
        foreach (var f in Directory.GetFiles(dir, "Jazz*.dll"))
            foreach (var t in Mono.Cecil.ModuleDefinition.ReadModule(f).GetTypes())
                foreach (var m in t.Methods.Where(m => m.HasBody))
                    foreach (var s in spots.Where(s => s[..s.IndexOf(':')] == t.Name + "." + m.Name))
                    {
                        int at = Convert.ToInt32(s[(s.IndexOf(':') + 1)..], 16);
                        Console.WriteLine(s + "  " + string.Join("  ", m.Body.Instructions.Where(i => i.Offset <= at + 6 && i.Offset > at - 45 && i.Operand != null).Select(i => (i.Offset == at ? ">>" : "") + (i.Operand is Mono.Cecil.MemberReference r ? r.DeclaringType?.Name + "." + r.Name : i.Operand is string q ? "'" + q + "'" : ""))));
                    }
    }
    public static void Fields(string dir, string name)
    {
        foreach (var f in Directory.GetFiles(dir, "Jazz*.dll")) foreach (var t in Mono.Cecil.ModuleDefinition.ReadModule(f).GetTypes()) if (t.Name == name) foreach (var x in t.Fields) Console.WriteLine((x.IsStatic ? "static " : "") + x.FieldType.Name + " " + x.Name);
    }
    public static void Sets(string dir, string[] names)
    {
        foreach (var f in Directory.GetFiles(dir, "Jazz*.dll")) foreach (var t in Mono.Cecil.ModuleDefinition.ReadModule(f).GetTypes()) foreach (var m in t.Methods.Where(m => m.HasBody)) foreach (var i in m.Body.Instructions)
            if (i.Operand is Mono.Cecil.MemberReference r && names.Contains(r.DeclaringType?.Name + "." + r.Name) && (r is Mono.Cecil.MethodReference || i.OpCode.Name.StartsWith("st"))) Console.WriteLine(r.DeclaringType.Name + "." + r.Name + "  <-  " + t.Name + "." + m.Name);
            else if (i.Operand is string s && names.Contains("'" + s + "'")) Console.WriteLine("'" + s + "'  <-  " + t.Name + "." + m.Name);
    }
}
