param(
  [Parameter(Mandatory=$true)][string]$Sts2InstallDir,
  [Parameter(Mandatory=$true)][string]$Types,
  [string]$Filter = ""
)

$typeList = $Types -split ';' | Where-Object { $_ }
$dll = Join-Path $Sts2InstallDir "data_sts2_windows_x86_64/sts2.dll"
$dllPath = (Resolve-Path $dll).Path
$dir = Split-Path $dllPath -Parent
$prev = [System.IO.Directory]::GetCurrentDirectory()
try {
  [System.IO.Directory]::SetCurrentDirectory($dir)
  $asm = [Reflection.Assembly]::LoadFrom($dllPath)
  $flags = [Reflection.BindingFlags]60  # Instance|Static|Public|NonPublic

  foreach ($typeName in $typeList) {
    $t = $asm.GetType($typeName.Trim())
    if (-not $t) {
      Write-Output "=== $typeName : NOT FOUND ==="
      continue
    }
    Write-Output "=== $($t.FullName) : $($t.BaseType) ==="
    foreach ($i in $t.GetInterfaces()) { Write-Output "  : interface $($i.FullName)" }
    foreach ($f in ($t.GetFields($flags) | Sort-Object Name)) {
      Write-Output "  FIELD  $($f.FieldType) $($f.Name) $(if($f.IsStatic){'[static]'})"
    }
    foreach ($p in ($t.GetProperties($flags) | Sort-Object Name)) {
      Write-Output "  PROP   $($p.PropertyType) $($p.Name) $(if($p.CanWrite){'{get;set;}'}else{'{get;}'})"
    }
    foreach ($m in ($t.GetMethods($flags) | Where-Object { -not $_.IsSpecialName } | Sort-Object Name)) {
      $ps = ($m.GetParameters() | ForEach-Object { "$($_.ParameterType) $($_.Name)" }) -join ", "
      $static = if ($m.IsStatic) { '[static]' } else { '' }
      Write-Output "  METHOD $($m.ReturnType) $($m.Name)($ps) $static"
    }
    Write-Output ""
  }
}
finally {
  [System.IO.Directory]::SetCurrentDirectory($prev)
}
