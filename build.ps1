$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root "src\MingRiHelper.cs"
$out  = Join-Path $root "明日助手.exe"
$wall = Join-Path $root "assets\wall.jpg"
$ico  = Join-Path $root "assets\app.ico"
$csc  = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { throw "找不到 csc.exe" }

$text = [System.IO.File]::ReadAllText($src, [System.Text.Encoding]::UTF8)
[System.IO.File]::WriteAllText($src, $text, (New-Object System.Text.UTF8Encoding($true)))

$a = @(
  "/nologo","/target:winexe","/platform:anycpu","/optimize+","/utf8output",
  "/out:$out",
  "/r:System.dll","/r:System.Core.dll","/r:System.Drawing.dll","/r:System.Windows.Forms.dll","/r:System.IO.Compression.dll","/r:System.IO.Compression.FileSystem.dll","/r:System.Net.Http.dll"
)
if (Test-Path $wall) { $a += "/resource:$wall,WallJpg" }
if (Test-Path $ico)  { $a += "/resource:$ico,AppIco"; $a += "/win32icon:$ico" }
& $csc @a "$src"
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }
Write-Host "编译成功: $out"