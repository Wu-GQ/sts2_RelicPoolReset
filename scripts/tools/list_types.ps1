param(
  [Parameter(Mandatory=$true)][string]$Sts2InstallDir,
  [Parameter(Mandatory=$true)][string]$NamespaceContains,
  [string]$NameContains = ""
)

$dll = Join-Path $Sts2InstallDir "data_sts2_windows_x86_64/sts2.dll"
$dllPath = (Resolve-Path $dll).Path
$dir = Split-Path $dllPath -Parent
$prev = [System.IO.Directory]::GetCurrentDirectory()
try {
  [System.IO.Directory]::SetCurrentDirectory($dir)
  $asm = [Reflection.Assembly]::LoadFrom($dllPath)
  $all = $null
  try { $all = $asm.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $all = $_.Exception.Types | Where-Object { $_ } }
  $all |
    Where-Object { $_.Namespace -and $_.Namespace.Contains($NamespaceContains) -and $_.Name.Contains($NameContains) } |
    ForEach-Object { $_.FullName } |
    Sort-Object
}
finally {
  [System.IO.Directory]::SetCurrentDirectory($prev)
}
