using System;
using System.IO;
using System.Linq;
using System.Reflection;
var smoker = args[0]; var managed = args[1]; var core = args[2];
var paths = Directory.GetFiles(managed, "*.dll").Concat(Directory.GetFiles(core, "*.dll")).Append(smoker)
    .GroupBy(Path.GetFileName).Select(g => g.First()).ToList();
using var ctx = new MetadataLoadContext(new PathAssemblyResolver(paths), "netstandard");
var asm = ctx.LoadFromAssemblyPath(smoker);
int ok = 0, bad = 0;
foreach (var t in asm.GetTypes())
{
    var classAttrs = t.GetCustomAttributesData().Where(a => a.AttributeType.Name == "HarmonyPatch").ToList();
    if (classAttrs.Count == 0) continue;
    Type target = null; string name = null; Type[] argTypes = null;
    void Read(CustomAttributeData a)
    {
        foreach (var arg in a.ConstructorArguments)
        {
            if (arg.Value is Type ty) target = ty;
            else if (arg.Value is string s) name = s;
            else if (arg.Value is System.Collections.ObjectModel.ReadOnlyCollection<CustomAttributeTypedArgument> arr) argTypes = arr.Select(x => (Type)x.Value).ToArray();
        }
    }
    foreach (var a in classAttrs) Read(a);
    var methodsWithAttrs = t.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
        .Where(m => m.GetCustomAttributesData().Any(a => a.AttributeType.Name == "HarmonyPatch")).ToList();
    var hasTargetMethods = t.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly).Any(m => m.Name == "TargetMethods" || m.Name == "TargetMethod");
    if (hasTargetMethods) { Console.WriteLine($"SKIP {t.Name}: TargetMethods (runtime)"); continue; }
    var targets = methodsWithAttrs.Count > 0
        ? methodsWithAttrs.Select(m => { var (tt, nn, aa) = (target, name, argTypes); foreach (var a in m.GetCustomAttributesData().Where(x => x.AttributeType.Name == "HarmonyPatch")) foreach (var arg in a.ConstructorArguments) { if (arg.Value is Type ty) tt = ty; else if (arg.Value is string s) nn = s; } return (tt, nn, aa, m.Name); }).ToList()
        : new() { (target, name, argTypes, "-") };
    foreach (var (tt, nn, aa, pm) in targets)
    {
        if (tt == null || nn == null) { Console.WriteLine($"??   {t.Name}.{pm}: target {tt?.Name} {nn}"); continue; }
        var found = tt.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(m => m.Name == nn).ToList();
        var props = tt.GetProperties(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(p => p.Name == nn).ToList();
        if (found.Count == 0 && props.Count == 0) { bad++; Console.WriteLine($"BAD  {t.Name}.{pm}: {tt.FullName}.{nn} not DECLARED there"); }
        else if (found.Count > 1 && aa == null) { Console.WriteLine($"AMB  {t.Name}.{pm}: {tt.Name}.{nn} has {found.Count} overloads, no arg types"); }
        else { ok++; }
    }
}
Console.WriteLine($"ok {ok}, bad {bad}");
