#Requires -Version 5.1
<#
.SYNOPSIS
    Checks that the game interfaces RelicPoolReset depends on still exist.

.DESCRIPTION
    Run this after a game update. It verifies the grab-bag fields, the relic factory, the player accessors, and
    the run-manager methods this mod patches. If any of them moved, the patches would silently stop matching, so
    this is the fastest way to tell whether the mod needs updating.

    sts2.dll targets .NET 9 and cannot be loaded by Windows PowerShell's reflection loader, so the actual
    inspection happens in a small dotnet helper. This script just drives it.

.PARAMETER Sts2InstallDir
    Game folder. Defaults to STS2_INSTALL_DIR from the environment or from .env next to this repo.

.EXAMPLE
    powershell -NoProfile -File scripts/tools/verify_relic_apis.ps1
#>
[CmdletBinding()]
param(
    [string]$Sts2InstallDir
)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

if (-not $Sts2InstallDir) {
    $envFile = Join-Path $projectRoot '.env'
    if (Test-Path $envFile) {
        foreach ($line in Get-Content $envFile) {
            if ($line -match '^\s*STS2_INSTALL_DIR\s*=\s*(.+?)\s*$') {
                $Sts2InstallDir = $Matches[1].Trim('"', "'")
                break
            }
        }
    }

    if (-not $Sts2InstallDir) { $Sts2InstallDir = $env:STS2_INSTALL_DIR }
}

if (-not $Sts2InstallDir) {
    throw 'STS2_INSTALL_DIR is not set. Pass -Sts2InstallDir or create .env from .env.example.'
}

$dataDir = Join-Path $Sts2InstallDir 'data_sts2_windows_x86_64'
if (-not (Test-Path (Join-Path $dataDir 'sts2.dll'))) {
    throw "Could not find sts2.dll under '$dataDir'."
}

# The reflection helper is generated under .tmp so it never ships with the mod.
$helperDir = Join-Path $projectRoot '.tmp\api-probe'
$helperSrc = Join-Path $helperDir 'ApiProbe'
if (-not (Test-Path $helperSrc)) {
    New-Item -ItemType Directory -Path $helperSrc -Force | Out-Null
}

$projPath = Join-Path $helperSrc 'ApiProbe.csproj'
@'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AssemblyName>ApiProbe</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="System.Reflection.MetadataLoadContext" Version="9.0.0" />
  </ItemGroup>
</Project>
'@ | Set-Content -Path $projPath -Encoding UTF8

$progPath = Join-Path $helperSrc 'Program.cs'
@'
using System.Reflection;

// Uses MetadataLoadContext so no game assembly is executed - only its metadata is read.
string dataDir = args[0];
string sts2Path = Path.Combine(dataDir, "sts2.dll");

string runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
var runtimeNames = Directory.GetFiles(runtimeDir, "*.dll").Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
var paths = new List<string>(Directory.GetFiles(runtimeDir, "*.dll")) { sts2Path };
paths.AddRange(Directory.GetFiles(dataDir, "*.dll")
    .Where(p => !runtimeNames.Contains(Path.GetFileName(p)))
    .Where(p => !string.Equals(p, sts2Path, StringComparison.OrdinalIgnoreCase)));

using var mlc = new MetadataLoadContext(new PathAssemblyResolver(paths.Distinct(StringComparer.OrdinalIgnoreCase)));
var asm = mlc.LoadFromAssemblyPath(sts2Path);

var problems = new List<string>();

Type Require(string name)
{
    var t = asm.GetType(name);
    if (t == null) { problems.Add($"missing type {name}"); }
    return t!;
}

void RequireMethod(Type? owner, string name, params Type[] args)
{
    if (owner == null) { return; }

    // MetadataLoadContext types cannot be mixed with runtime Type instances in GetMethod. A count of 0 means
    // "any signature", which is all the checks that only care about the member existing need.
    var candidates = owner
        .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
        .Where(m => m.Name == name && (args.Length == 0 || m.GetParameters().Length == args.Length))
        .ToList();

    if (candidates.Count == 0)
    {
        problems.Add(args.Length == 0
            ? $"missing method {owner.Name}.{name}"
            : $"missing method {owner.Name}.{name} with {args.Length} parameter(s)");
    }
}

void RequireField(Type? owner, string name)
{
    if (owner == null) { return; }
    if (owner.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static) == null)
    {
        problems.Add($"missing field {owner.Name}.{name}");
    }
}

void RequireProp(Type? owner, string name)
{
    if (owner == null) { return; }
    if (owner.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static) == null)
    {
        problems.Add($"missing property {owner.Name}.{name}");
    }
}

var bag = Require("MegaCrit.Sts2.Core.Runs.RelicGrabBag");
var factory = Require("MegaCrit.Sts2.Core.Factories.RelicFactory");
var player = Require("MegaCrit.Sts2.Core.Entities.Players.Player");
var rarity = Require("MegaCrit.Sts2.Core.Entities.Relics.RelicRarity");
var runState = Require("MegaCrit.Sts2.Core.Runs.IRunState");
var relicModel = Require("MegaCrit.Sts2.Core.Models.RelicModel");
var modelId = Require("MegaCrit.Sts2.Core.Models.ModelId");
var relicPool = Require("MegaCrit.Sts2.Core.Models.RelicPoolModel");
var sharedPool = Require("MegaCrit.Sts2.Core.Models.RelicPools.SharedRelicPool");
var character = Require("MegaCrit.Sts2.Core.Models.CharacterModel");
var modelDb = Require("MegaCrit.Sts2.Core.Models.ModelDb");
var stringHelper = Require("MegaCrit.Sts2.Core.Helpers.StringHelper");
var runRngSet = Require("MegaCrit.Sts2.Core.Runs.RunRngSet");

// The one private field this mod reads and writes through Harmony Traverse.
RequireField(bag, "_deques");

// Pull paths the loop postfixes are attached to.
var filter = typeof(Func<,>).MakeGenericType(relicModel, typeof(bool));
RequireMethod(bag, "PullFromFront", rarity, filter, runState);
RequireMethod(bag, "PullFromBack", rarity, filter, runState);

// Ownership and identity.
RequireProp(player, "RelicGrabBag");
RequireProp(player, "Relics");
RequireProp(player, "NetId");
RequireProp(player, "UnlockState");
RequireProp(player, "Character");
RequireProp(character, "RelicPool");

// The candidate pool is rebuilt from vanilla's own Populate(Player, Rng) expression, so these must exist.
RequireMethod(sharedPool, "GetUnlockedRelics");
RequireMethod(relicPool, "GetUnlockedRelics");
if (modelDb != null && modelDb.GetMethods(BindingFlags.Public | BindingFlags.Static).All(m => m.Name != "RelicPool")) { problems.Add("missing ModelDb.RelicPool<T>()"); }

// Run identity: StringSeed is the value both peers and a reload agree on.
RequireProp(runState, "Rng");
RequireProp(runState, "SharedRelicGrabBag");
var playerCollection = Require("MegaCrit.Sts2.Core.Runs.IPlayerCollection");
RequireProp(playerCollection, "Players");
RequireProp(runRngSet, "StringSeed");
RequireMethod(stringHelper, "GetDeterministicHashCode");

// Id round-trip: snapshots never store models, only ModelId strings.
RequireMethod(modelId, "Deserialize", typeof(string));
if (rarity != null && !Enum.GetNames(rarity).Contains("Common")) { problems.Add("RelicRarity.Common is missing"); }
if (factory != null && factory.GetProperty("FallbackRelic", BindingFlags.Public | BindingFlags.Static) == null)
{
    problems.Add("missing RelicFactory.FallbackRelic");
}

if (problems.Count == 0)
{
    Console.WriteLine("OK: every interface RelicPoolReset depends on is present.");
    return 0;
}

Console.WriteLine($"FAILED: {problems.Count} interface problem(s).");
foreach (var p in problems) { Console.WriteLine($"  - {p}"); }
return 1;
'@ | Set-Content -Path $progPath -Encoding UTF8

Write-Host "Probing $dataDir ..." -ForegroundColor Cyan
& dotnet run --project $projPath -c Release -- $dataDir
exit $LASTEXITCODE
