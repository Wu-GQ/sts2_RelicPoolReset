using System.Reflection;

// Applies RelicPoolReset's Harmony patches against a real sts2.dll and reports whether each one bound.
// Run after a game update: a patch whose target moved would otherwise fail silently at runtime.
//
//   dotnet run --project tools/patchcheck/PatchCheck.csproj -- "<game dir>/data_sts2_windows_x86_64"
//
// If the data folder is omitted, STS2_INSTALL_DIR or a repo-root .env file is used. There is no
// machine-local default path.

var repoRoot = FindRepoRoot();
var gameData = ResolveGameData(args, repoRoot);
if (gameData == null)
{
    Console.Error.WriteLine(
        "Game data folder not set. Pass it as the first argument, set STS2_INSTALL_DIR, or add it to .env.");
    return 1;
}

var modDll = args.Length > 1
    ? args[1]
    : Path.Combine(repoRoot ?? Directory.GetCurrentDirectory(), "bin", "Release", "net9.0", "RelicPoolReset.dll");

if (!File.Exists(modDll))
{
    Console.Error.WriteLine($"Mod DLL not found: {modDll}");
    return 1;
}

AppDomain.CurrentDomain.AssemblyResolve += (_, request) =>
{
    var name = new AssemblyName(request.Name).Name + ".dll";
    var candidate = Path.Combine(gameData, name);
    return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
};

return Verifier.Run(gameData, Path.GetFullPath(modDll));

static string? FindRepoRoot()
{
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "RelicPoolReset.csproj")))
            {
                return dir.FullName;
            }
        }
    }

    return null;
}

static string? ReadInstallDirFromDotEnv(string? repoRoot)
{
    if (repoRoot == null)
    {
        return null;
    }

    var envFile = Path.Combine(repoRoot, ".env");
    if (!File.Exists(envFile))
    {
        return null;
    }

    foreach (var line in File.ReadAllLines(envFile))
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith("STS2_INSTALL_DIR=", StringComparison.Ordinal))
        {
            return trimmed["STS2_INSTALL_DIR=".Length..].Trim().Trim('"', '\'');
        }
    }

    return null;
}

static string? ResolveGameData(string[] args, string? repoRoot)
{
    string? candidate = args.Length > 0
        ? args[0]
        : Environment.GetEnvironmentVariable("STS2_INSTALL_DIR") ?? ReadInstallDirFromDotEnv(repoRoot);

    if (string.IsNullOrWhiteSpace(candidate))
    {
        return null;
    }

    if (File.Exists(Path.Combine(candidate, "sts2.dll")))
    {
        return Path.GetFullPath(candidate);
    }

    var nested = Path.Combine(candidate, "data_sts2_windows_x86_64");
    if (File.Exists(Path.Combine(nested, "sts2.dll")))
    {
        return Path.GetFullPath(nested);
    }

    Console.Error.WriteLine($"Could not find sts2.dll under '{candidate}'.");
    return null;
}

internal static class Verifier
{
    public static int Run(string gameData, string modDll)
    {
        var mod = Assembly.LoadFrom(modDll);
        Console.WriteLine($"mod: {mod.GetName().Name} {mod.GetName().Version}");

        var harmonyType = Type.GetType("HarmonyLib.Harmony, 0Harmony", throwOnError: true)!;
        var harmony = Activator.CreateInstance(harmonyType, "relicpoolreset.patchcheck")!;
        var createClassProcessor = harmonyType.GetMethod("CreateClassProcessor")!;

        var failures = new List<string>();
        var classes = mod.GetTypes()
            .Where(t => t.GetCustomAttributes().Any(a => a.GetType().Name == "HarmonyPatch"))
            .OrderBy(t => t.FullName)
            .ToList();

        foreach (var type in classes)
        {
            try
            {
                var processor = createClassProcessor.Invoke(harmony, [type])!;
                var patched = processor.GetType().GetMethod("Patch")!.Invoke(processor, null);
                var count = patched is System.Collections.IEnumerable e ? e.Cast<object>().Count() : -1;
                Console.WriteLine($"  PATCHED  {type.Name} ({count} method(s))");
            }
            catch (Exception ex)
            {
                var inner = ex is TargetInvocationException tie ? tie.InnerException ?? ex : ex;
                failures.Add($"{type.Name}: {inner.Message}");
                Console.WriteLine($"  FAILED   {type.Name}: {inner.Message}");
            }
        }

        var patchedMethods = (harmonyType.GetMethod("GetPatchedMethods")!.Invoke(harmony, null) as System.Collections.IEnumerable)?
            .Cast<MethodBase>()
            .Select(m => $"{m.DeclaringType?.Name}.{m.Name}")
            .OrderBy(n => n)
            .ToList() ?? [];

        Console.WriteLine($"\n{patchedMethods.Count} patched method(s):");
        foreach (var name in patchedMethods)
        {
            Console.WriteLine($"  - {name}");
        }

        // Each behaviour depends on at least these targets still existing.
        var expected = new (string Name, int Minimum)[]
        {
            ("PullFromFront", 1),
            ("PullFromBack", 1),
        };

        Console.WriteLine("\nExpected targets:");
        foreach (var (name, minimum) in expected)
        {
            var hits = patchedMethods.Count(n => n.EndsWith("." + name, StringComparison.Ordinal));
            var ok = hits >= minimum;
            Console.WriteLine($"  {(ok ? "OK" : "MISSING")} ({hits}/{minimum})  {name}");
            if (!ok)
            {
                failures.Add($"{name}: expected at least {minimum} patch(es), found {hits}");
            }
        }

        Console.WriteLine();
        if (failures.Count == 0)
        {
            Console.WriteLine("RESULT: all patches bound successfully.");
            return 0;
        }

        Console.WriteLine($"RESULT: {failures.Count} problem(s).");
        foreach (var failure in failures)
        {
            Console.WriteLine($"  - {failure}");
        }

        return 1;
    }
}
