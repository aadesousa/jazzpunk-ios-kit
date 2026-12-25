using Mono.Cecil; using Mono.Cecil.Cil;
// Rewrites the compiled assemblies of your copy of the game so they load in Unity 2022.3 on an iPhone. IL in, IL out; no source is produced.
//  - renames Assembly-CSharp & co (Unity reserves those names)          - points removed Unity 4 types and calls at JazzShim
//  - sends input, settings, screen and pointer calls to JazzShim        - empties the Steam and PlayStation native imports
class Patcher
{
    public static readonly Dictionary<string, string> Rename = new() { ["Assembly-CSharp"] = "JazzGame", ["Assembly-CSharp-firstpass"] = "JazzGameFirst", ["Assembly-UnityScript"] = "JazzScript", ["Assembly-UnityScript-firstpass"] = "JazzScriptFirst" };
    static readonly HashSet<string> ToShim = new() { "ParticleEmitter", "GUIText", "GUITexture", "Network", "NetworkView", "NetworkPlayer", "NetworkConnectionError", "NetworkDisconnection", "NetworkPeerType", "RPC", "RPCMode" };
    static readonly HashSet<string> ToAI = new() { "NavMesh", "NavMeshAgent", "NavMeshHit", "NavMeshObstacle", "NavMeshPath", "OffMeshLinkData" };
    // whole classes served by another class with the same method names
    static readonly Dictionary<string, string> Classes = new() { ["UnityEngine.Input"] = "JazzInput", ["UnityEngine.PlayerPrefs"] = "JazzPrefs", ["UnityEngine.Screen"] = "JazzScreen", ["UnityEngine.GUI"] = "JazzCursor" };
    readonly ModuleDefinition shim; readonly SortedDictionary<string, int> done = new(); int stubs, hooks;
    public Patcher(string shimDll) { shim = ModuleDefinition.ReadModule(shimDll); }

    static string Key(TypeReference t) => t is ByReferenceType b ? Key(b.ElementType) + "&" : t is ArrayType a ? Key(a.ElementType) + "[]" : t.Name;
    MethodReference Find(ModuleDefinition m, string cls, string name, IEnumerable<string> ps, string ret)
    {
        var want = string.Join(",", ps);
        var d = shim.GetType("JazzShim." + cls)?.Methods.FirstOrDefault(x => x.IsStatic && x.IsPublic && x.Name == name && string.Join(",", x.Parameters.Select(p => Key(p.ParameterType))) == want);
        if (d == null) return null;
        if (Key(d.ReturnType) != ret) throw new Exception($"{cls}.{name}({want}) returns {Key(d.ReturnType)}, the game expects {ret}");
        return Import(m, d);
    }
    // Import by hand: the shim was compiled against stand-in Unity types, the game must keep its own UnityEngine reference.
    MethodReference Import(ModuleDefinition m, MethodDefinition d)
    {
        var r = new MethodReference(d.Name, T(m, d.ReturnType), Shim(m, d.DeclaringType.Name)) { HasThis = false };
        foreach (var p in d.Parameters) r.Parameters.Add(new ParameterDefinition(T(m, p.ParameterType)));
        return r;
    }
    AssemblyNameReference ShimRef(ModuleDefinition m) { var a = m.AssemblyReferences.FirstOrDefault(x => x.Name == "JazzShim"); if (a == null) m.AssemblyReferences.Add(a = new AssemblyNameReference("JazzShim", new Version(0, 0, 0, 0))); return a; }
    TypeReference Shim(ModuleDefinition m, string n) => new(  "JazzShim", n, m, ShimRef(m));
    TypeReference T(ModuleDefinition m, TypeReference t)
    {
        if (t is ByReferenceType b) return new ByReferenceType(T(m, b.ElementType));
        if (t is ArrayType a) return new ArrayType(T(m, a.ElementType));
        if (t.Namespace == "System" && t.IsPrimitive || t.FullName is "System.Void" or "System.String" or "System.Object")
            return t.MetadataType switch { MetadataType.Void => m.TypeSystem.Void, MetadataType.Boolean => m.TypeSystem.Boolean, MetadataType.Int32 => m.TypeSystem.Int32, MetadataType.Single => m.TypeSystem.Single, MetadataType.String => m.TypeSystem.String, MetadataType.Byte => m.TypeSystem.Byte, MetadataType.Object => m.TypeSystem.Object, _ => throw new Exception("type " + t) };
        if (t.Namespace == "JazzShim") return Shim(m, t.Name);
        var have = m.GetTypeReferences().FirstOrDefault(x => x.FullName == t.FullName); if (have != null) return have;
        return new TypeReference(t.Namespace, t.Name, m, m.AssemblyReferences.First(x => x.Name == "UnityEngine"), t.IsValueType);
    }

    public void Run(string dir, string file, string outDir)
    {
        var res = new DefaultAssemblyResolver(); res.AddSearchDirectory(dir);
        var asm = AssemblyDefinition.ReadAssembly(Path.Combine(dir, file + ".dll"), new ReaderParameters { AssemblyResolver = res, InMemory = true }); var m = asm.MainModule;
        var bodies = m.GetTypes().ToArray().SelectMany(t => t.Methods).Where(x => x.HasBody).ToArray();

        // 1. single calls, while the names are still the old ones
        foreach (var meth in bodies) foreach (var i in meth.Body.Instructions)
        {
            if (i.Operand is GenericInstanceMethod gm && gm.ElementMethod.Name == "AddComponent" && gm.DeclaringType.FullName == "UnityEngine.GameObject" && gm.GenericArguments[0].FullName == "UnityEngine.Rigidbody")
            { i.OpCode = OpCodes.Call; i.Operand = Find(m, "Compat", "GameObject_AddRigidbody", new List<string> { "GameObject" }, "Rigidbody") ?? throw new Exception("AddRigidbody"); done["GameObject.AddComponent<Rigidbody>"] = done.GetValueOrDefault("GameObject.AddComponent<Rigidbody>") + 1; continue; }
            if (i.OpCode.Code == Code.Newobj && i.Operand is MethodReference { FullName: "System.Void UnityEngine.Texture::.ctor()" }) // private since Unity 5
            { i.OpCode = OpCodes.Call; i.Operand = Find(m, "Compat", "NewTexture", new List<string>(), "Texture") ?? throw new Exception("NewTexture"); done["new Texture()"] = done.GetValueOrDefault("new Texture()") + 1; continue; }
            if (i.Operand is MethodReference dy && dy.DeclaringType.Name is ("UnityRuntimeServices" or "RuntimeServices") && dy.Name is ("GetProperty" or "SetProperty"))
            { i.Operand = Find(m, "JazzDynamic", dy.Name, dy.Parameters.Select(p => Key(p.ParameterType)), Key(dy.ReturnType)) ?? throw new Exception("dynamic " + dy.FullName); done["by-name " + dy.Name] = done.GetValueOrDefault("by-name " + dy.Name) + 1; continue; }
            if (i.Operand is not MethodReference r || r is GenericInstanceMethod || r.DeclaringType is ArrayType or GenericInstanceType || !r.DeclaringType.Namespace.StartsWith("UnityEngine") || r.DeclaringType.Scope is ModuleDefinition) continue;
            if (i.OpCode.Code is not (Code.Call or Code.Callvirt or Code.Ldftn or Code.Ldvirtftn)) continue;
            var ps = r.Parameters.Select(p => Key(p.ParameterType)).ToList(); var ret = Key(r.ReturnType == null ? m.TypeSystem.Void : r.ReturnType); var ty = r.DeclaringType; MethodReference to = null;
            if (Classes.TryGetValue(ty.FullName, out var cls))
            {
                bool look = ty.Name == "Input" && r.Name == "GetAxis" && meth.DeclaringType.FullName is ("MouseLook" or "mouselook_smooth");
                to = Find(m, cls, (cls == "JazzCursor" ? "GUI_" : "") + (look ? "GetAxisNoMouse" : r.Name), ps, ret);
                if (to == null && ty.Name is "Input" && r.Name is not ("get_touchSupported")) if (r.Name is not ("get_mouseScrollDelta" or "get_mousePresent" or "get_compositionString" or "set_imeCompositionMode" or "set_compositionCursorPos")) throw new Exception($"no JazzInput.{r.Name}({string.Join(",", ps)})");
            }
            else
            {
                if (r.HasThis) ps.Insert(0, ty.Name == "MovieTexture" ? "Texture" : Key(ty) + (ty.IsValueType || ty.Name == "SoftJointLimit" ? "&" : ""));
                to = Find(m, "Compat", ty.Name + "_" + r.Name, ps, ret);
            }
            if (to == null) continue;
            if (i.OpCode.Code is Code.Ldftn or Code.Ldvirtftn) throw new Exception("delegate to replaced call " + r.FullName);
            i.OpCode = OpCodes.Call; i.Operand = to; var k = ty.Name + "." + r.Name; done[k] = done.GetValueOrDefault(k) + 1;
        }

        foreach (var x in m.GetTypes().SelectMany(t => t.Methods).Where(x => x.Name == "OnLevelWasLoaded")) { x.Name = "JazzLevelWasLoaded"; done["OnLevelWasLoaded handlers"] = done.GetValueOrDefault("OnLevelWasLoaded handlers") + 1; }

        // 2. whole types
        foreach (var t in m.GetTypeReferences().ToArray())
        {
            if (t.Namespace != "UnityEngine" || t.IsNested) continue;
            if (ToShim.Contains(t.Name)) { t.Namespace = "JazzShim"; t.Scope = ShimRef(m); }
            else if (ToAI.Contains(t.Name)) t.Namespace = "UnityEngine.AI";
            else if (t.Name == "MovieTexture") t.Name = "Texture";
        }

        // 3. rumble and the vibration switch
        if (file == "Assembly-CSharp")
        {
            var ps = m.GetType("PSUtils");
            Hook(m, ps, "Rumble", 3, "Rumble"); Hook(m, ps, "Rumble", 4, "RumblePad"); Hook(m, ps, "RumbleTo", 5, "RumbleTo");
            Hook(m, ps, "StopRumbleMotors", 1, "StopPad"); Hook(m, ps, "StopRumbleMotors2", 0, "Stop"); Hook(m, ps, "KillAllRumble", 0, "Stop"); Hook(m, ps, "StopRumble", 0, "Stop");
            Hook(m, m.GetType("InputOptionsMenu"), "DrawUseGamepad", 0, "DrawToggle"); // only runs while that menu is open
        }

        // 4. native imports: return nothing, zero or false
        foreach (var x in m.GetTypes().SelectMany(t => t.Methods).Where(x => x.IsPInvokeImpl).ToArray())
        {
            x.PInvokeInfo = null; x.IsPInvokeImpl = false; /* in this order: the first sets the flag again */ x.IsPreserveSig = false; x.ImplAttributes = MethodImplAttributes.IL; x.Body = new MethodBody(x); var il = x.Body.GetILProcessor(); x.Body.InitLocals = true;
            foreach (var p in x.Parameters.Where(p => p.ParameterType is ByReferenceType && p.IsOut)) { il.Emit(OpCodes.Ldarg, p); il.Emit(OpCodes.Initobj, ((ByReferenceType)p.ParameterType).ElementType); }
            if (x.ReturnType.MetadataType != MetadataType.Void) { var v = new VariableDefinition(x.ReturnType); x.Body.Variables.Add(v); il.Emit(OpCodes.Ldloca, v); il.Emit(OpCodes.Initobj, x.ReturnType); il.Emit(OpCodes.Ldloc, v); }
            il.Emit(OpCodes.Ret); stubs++;
        }

        // 5. names
        foreach (var a in m.AssemblyReferences) { if (Rename.TryGetValue(a.Name, out var n)) a.Name = n; }
        // attributes such as RequireComponent(typeof(X)) name the assembly of X in plain text
        foreach (var c in Attributes(m))
        {
            var ps = c.Constructor.Parameters;
            for (int k = 0; k < c.ConstructorArguments.Count; k++) if (c.ConstructorArguments[k].Value is TypeReference t)
            {
                var full = t.FullName; TypeReference to = m.GetType(full);
                if (to == null && Rename.TryGetValue(t.Scope.Name, out var nn)) { var r = m.AssemblyReferences.FirstOrDefault(a => a.Name == nn); if (r == null) m.AssemblyReferences.Add(r = new AssemblyNameReference(nn, new Version(0, 0, 0, 0))); to = new TypeReference(t.Namespace, t.Name, m, r); }
                if (to == null && t.Namespace == "UnityEngine" && ToShim.Contains(t.Name)) to = new TypeReference("JazzShim", t.Name, m, ShimRef(m));
                if (to == null && t.Namespace == "UnityEngine" && ToAI.Contains(t.Name)) to = new TypeReference("UnityEngine.AI", t.Name, m, t.Scope);
                if (to == null) continue;
                c.ConstructorArguments[k] = new CustomAttributeArgument(c.ConstructorArguments[k].Type, to); done["types named in attributes"] = done.GetValueOrDefault("types named in attributes") + 1;
            }
        }
        if (Rename.TryGetValue(asm.Name.Name, out var me)) { asm.Name.Name = me; m.Name = me + ".dll"; }
        asm.Name.PublicKey = Array.Empty<byte>(); asm.Name.HasPublicKey = false; m.Attributes &= ~ModuleAttributes.StrongNameSigned;
        asm.Write(Path.Combine(outDir, asm.Name.Name + ".dll"));
        Console.WriteLine($"{file} -> {asm.Name.Name}.dll");
    }
    public static IEnumerable<CustomAttribute> Attributes(ModuleDefinition m) => m.Assembly.CustomAttributes.Concat(m.GetTypes().SelectMany(t => t.CustomAttributes.Concat(t.Fields.SelectMany(f => f.CustomAttributes)).Concat(t.Methods.SelectMany(f => f.CustomAttributes)).Concat(t.Properties.SelectMany(f => f.CustomAttributes))));
    void Hook(ModuleDefinition m, TypeDefinition t, string name, int n, string to)
    {
        var x = t.Methods.Single(q => q.Name == name && q.Parameters.Count == n); var call = Find(m, "JazzRumble", to, x.Parameters.Select(p => Key(p.ParameterType)), "Void") ?? throw new Exception("no JazzRumble." + to);
        var il = x.Body.GetILProcessor(); var first = x.Body.Instructions[0]; foreach (var p in x.Parameters) il.InsertBefore(first, il.Create(OpCodes.Ldarg, p)); il.InsertBefore(first, il.Create(OpCodes.Call, call)); hooks++;
    }
    // every JazzShim reference in the patched files must exist in the compiled shim; and no native import may be left
    public static int CheckShim(string dir, string shimDll)
    {
        var rs = new DefaultAssemblyResolver(); rs.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(shimDll)));
        var s = ModuleDefinition.ReadModule(shimDll, new ReaderParameters { AssemblyResolver = rs }); int bad = 0, n = 0;
        foreach (var f in Directory.GetFiles(dir, "*.dll")) { var m = ModuleDefinition.ReadModule(f);
            foreach (var r in m.AssemblyReferences) if (Rename.ContainsKey(r.Name)) { Console.WriteLine($"{f}: still refers to {r.Name}"); bad++; }
            foreach (var c in Attributes(m)) foreach (var v in c.ConstructorArguments) if (v.Value is TypeReference t) { var sc = t.Scope is ModuleDefinition ? "(itself)" : t.Scope.Name; if (Environment.GetEnvironmentVariable("SHOW") != null) Console.WriteLine($"  {m.Name}: {c.AttributeType.Name}({t.FullName}, {sc})"); if (Rename.ContainsKey(sc) || t.Namespace == "UnityEngine" && (ToShim.Contains(t.Name) || ToAI.Contains(t.Name))) { Console.WriteLine($"{f}: attribute still names {t.FullName} in {sc}"); bad++; } }
            foreach (var t in m.GetTypes()) foreach (var x in t.Methods) if (x.IsPInvokeImpl) { Console.WriteLine("import left: " + x.FullName); bad++; }
            foreach (var t in m.GetTypeReferences().Where(t => t.Scope.Name == "JazzShim")) { n++; if (s.GetType(t.FullName) == null) { Console.WriteLine("missing type " + t.FullName); bad++; } }
            foreach (var r in m.GetMemberReferences().Where(r => r.DeclaringType?.Scope?.Name == "JazzShim").OfType<MethodReference>())
            {
                n++; bool ok = false; for (var t = s.GetType(r.DeclaringType.FullName); t != null; t = t.BaseType?.Resolve()) ok |= t.Methods.Any(q => q.Name == r.Name && q.HasThis == r.HasThis && q.ReturnType.Name == r.ReturnType.Name && q.Parameters.Select(p => p.ParameterType.Name).SequenceEqual(r.Parameters.Select(p => p.ParameterType.Name)));
                if (!ok) { Console.WriteLine("missing " + r.FullName); bad++; }
            }
        }
        Console.WriteLine($"{n} JazzShim references checked, {bad} problems"); return bad > 0 ? 3 : 0;
    }
    public void Report() { foreach (var d in done) Console.WriteLine($"  {d.Value,5}  {d.Key}"); Console.WriteLine($"{done.Values.Sum()} calls redirected, {stubs} native imports emptied, {hooks} rumble/menu hooks"); }
}
