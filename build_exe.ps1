$ErrorActionPreference = "Stop"

$workDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc)) {
    throw "Cannot find csc.exe at $csc"
}

$halconRoot = $env:HALCONROOT
if ([string]::IsNullOrWhiteSpace($halconRoot)) {
    $halconRoot = "D:\govion_software\officeSoftware\halcon"
}

$halconCandidates = @(
    (Join-Path $halconRoot "bin\dotnet35\halcondotnet.dll"),
    (Join-Path $halconRoot "bin\dotnet20\halcondotnet.dll"),
    (Join-Path $halconRoot "bin\dotnet\halcondotnet.dll")
)
$halconDll = $halconCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $halconDll) {
    $found = Get-ChildItem -LiteralPath (Join-Path $halconRoot "bin") -Recurse -Filter "halcondotnet*.dll" | Select-Object -First 1
    if ($found) { $halconDll = $found.FullName }
    else { throw "Cannot find halcondotnet.dll under $halconRoot" }
}

$srcFile = Join-Path $workDir "HalconMatchingGui.cs"
if (-not (Test-Path -LiteralPath $srcFile)) {
    throw "Cannot find source file: $srcFile"
}
$srcFiles = @($srcFile)
$modelsDir = Join-Path $workDir "Models"
if (Test-Path -LiteralPath $modelsDir) {
    $srcFiles += Get-ChildItem -LiteralPath $modelsDir -Filter "*.cs" | Sort-Object Name | Select-Object -ExpandProperty FullName
}

$outAsciiExe = Join-Path $workDir "HalconMatchingApp.exe"

Write-Host "Using C# Compiler: $csc"
Write-Host "Using HalconDotNet: $halconDll"

& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /utf8output `
    "/out:$outAsciiExe" `
    "/r:$halconDll" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    $srcFiles

if ($LASTEXITCODE -ne 0) {
    throw "csc.exe compilation failed with exit code $LASTEXITCODE"
}

Copy-Item -LiteralPath $halconDll -Destination (Join-Path $workDir "halcondotnet.dll") -Force

Write-Host "Successfully built:"
Get-Item -LiteralPath $outAsciiExe, (Join-Path $workDir "halcondotnet.dll") | Select-Object Name, Length, LastWriteTime
