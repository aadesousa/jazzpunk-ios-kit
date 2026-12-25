using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp;
// Type-checks the port's own C# against Unity's published reference source (read only, never built or shipped): only errors in the port's files count.
static class TypeCheck
{
    public static int Run(string csref, string[] mine)
    {
        bool win = mine[0] == "win"; if (win) mine = mine[1..]; // the Windows test build instead of iPhone
        var defs = "UNITY_EDITOR UNITY_2022 UNITY_2022_3 UNITY_2022_3_OR_NEWER UNITY_2017_1_OR_NEWER UNITY_2018_1_OR_NEWER UNITY_2019_1_OR_NEWER UNITY_2020_1_OR_NEWER UNITY_2021_1_OR_NEWER UNITY_IOS UNITY_IPHONE ENABLE_AUDIO ENABLE_VIDEO ENABLE_PHYSICS ENABLE_IMGUI ENABLE_MONO ENABLE_DOTNET UNITY_64".Split(' ');
        if (win) defs = defs.Where(d => d is not ("UNITY_IOS" or "UNITY_IPHONE" or "UNITY_EDITOR")).Append("UNITY_STANDALONE_WIN").Append("PLATFORM_STANDALONE_WIN").ToArray();
        var o = new CSharpParseOptions(LanguageVersion.CSharp11, preprocessorSymbols: defs); var my = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: defs);
        IEnumerable<string> cs(string d) => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories);
        var lib = cs(csref).Where(f => !f.Contains("/artifacts/") && !f.Contains("/Tests/") && !f.Contains("/Tools/") && !f.Contains("/External/")).AsParallel().WithDegreeOfParallelism(2).Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), o, f)).ToList();
        var own = mine.SelectMany(m => Directory.Exists(m) ? cs(m) : new[] { m }).Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), o, f)).ToList();
        var bcl = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(':').Where(p => Path.GetFileName(p).StartsWith("System") || p.EndsWith("mscorlib.dll") || p.EndsWith("netstandard.dll")).Select(p => MetadataReference.CreateFromFile(p));
        var c = CSharpCompilation.Create("check", lib.Concat(own), bcl, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, metadataImportOptions: MetadataImportOptions.Public));
        int bad = 0; foreach (var t in own) foreach (var d in c.GetSemanticModel(t).GetDiagnostics()) if (d.Severity == DiagnosticSeverity.Error || d.Id is "CS0618" or "CS0612") { if (d.Severity == DiagnosticSeverity.Error) bad++; Console.WriteLine(d); }
        Console.WriteLine($"{own.Count} files checked against {lib.Count} reference files: {bad} errors"); return bad > 0 ? 3 : 0;
    }
}
