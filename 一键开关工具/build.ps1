$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$parentDir = Split-Path -Parent $root
$outDir = Join-Path $parentDir 'dll成品'

$verDllPath = Join-Path $outDir 'version.dll'
$dsDllPath  = Join-Path $outDir 'dsound.dll'
$asiPath    = Join-Path $outDir 'DS3NoBotPersonality.asi'

foreach ($req in @($verDllPath, $dsDllPath, $asiPath)) {
  if (-not (Test-Path -LiteralPath $req)) {
    throw "未找到内嵌目标文件：$req（请先在上一级目录运行 build.ps1）"
  }
}

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
  $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) {
  throw '未找到 .NET Framework csc.exe 编译器。'
}

$outExe = Join-Path $root 'DS3BotVoiceToggle.exe'
$manifest = Join-Path $root 'src\app.manifest'
$sources = @(
  (Join-Path $root 'src\Program.cs'),
  (Join-Path $root 'src\ToggleCore.cs'),
  (Join-Path $root 'src\TauPatchManager.cs'),
  (Join-Path $root 'src\TauPatchDialogs.cs'),
  (Join-Path $root 'src\MainForm.cs')
)

$argsList = @(
  '/nologo',
  '/target:winexe',
  '/optimize+',
  '/utf8output',
  "/win32manifest:$manifest",
  "/resource:$verDllPath,DS3BotVoiceToggle.version.dll",
  "/resource:$dsDllPath,DS3BotVoiceToggle.dsound.dll",
  "/resource:$asiPath,DS3BotVoiceToggle.DS3NoBotPersonality.asi",
  "/out:$outExe",
  '/reference:System.dll',
  '/reference:System.Core.dll',
  '/reference:System.Drawing.dll',
  '/reference:System.Windows.Forms.dll',
  '/reference:System.IO.Compression.dll',
  '/reference:System.IO.Compression.FileSystem.dll'
) + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
  throw "编译失败，退出码：$LASTEXITCODE"
}

$info = Get-Item -LiteralPath $outExe
Write-Host ("编译成功：{0} ({1:N1} KB)" -f $info.FullName, ($info.Length / 1KB))
