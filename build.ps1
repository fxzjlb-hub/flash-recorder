$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc)) { throw "未找到 .NET Framework 4.x csc.exe" }
$dist = Join-Path $root "dist"
$obj = Join-Path $root "obj"
New-Item -ItemType Directory -Force -Path $dist, $obj | Out-Null
$output = Join-Path $dist "FlashRecorder.exe"
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Force }
$sources = Get-ChildItem -LiteralPath (Join-Path $root "src") -Filter *.cs | Sort-Object Name | ForEach-Object { $_.FullName }
$argsList = @("/nologo", "/target:winexe", "/platform:x64", "/optimize+", "/codepage:65001", "/out:$output", "/win32icon:$(Join-Path $root `"assets\app.ico`")", "/win32manifest:$(Join-Path $root `"app.manifest`")")
$resources = @(
  @("ui\MainWindow.xaml", "FlashRecorder.UI.MainWindow.xaml"),
  @("ui\Toast.xaml", "FlashRecorder.UI.Toast.xaml"),
  @("assets\ffmpeg.exe.gz", "FlashRecorder.Embedded.ffmpeg.exe.gz"),
  @("assets\app.ico", "FlashRecorder.Embedded.app.ico"),
  @("assets\app-rec.ico", "FlashRecorder.Embedded.app-rec.ico")
)
foreach ($item in $resources) {
  $resPath = Join-Path $root $item[0]
  if (-not (Test-Path -LiteralPath $resPath)) { throw "缺少资源: $resPath" }
  $argsList += "/resource:$resPath,$($item[1])"
}
$wpf = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\WPF"
$argsList += @("PresentationFramework.dll", "PresentationCore.dll", "WindowsBase.dll") | ForEach-Object { "/r:" + (Join-Path $wpf $_) }
$argsList += @("System.Xaml.dll", "System.Windows.Forms.dll", "System.Drawing.dll", "System.dll", "System.Core.dll", "System.Xml.dll") | ForEach-Object { "/r:$_" }
$argsList += $sources
$response = Join-Path $obj "csc.rsp"
# Quote each argument as an independent response-file line.
$escaped = $argsList | ForEach-Object { if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ } }
Set-Content -LiteralPath $response -Value $escaped -Encoding Unicode
& $csc "@$response"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$file = Get-Item -LiteralPath $output
Write-Host ("Build OK: {0} ({1:N0} bytes)" -f $file.FullName, $file.Length)