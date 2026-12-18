$ErrorActionPreference = "Stop"

# 项目根目录（本脚本所在目录）
$workDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir  = Join-Path $workDir "src"
$outDir  = Join-Path $workDir "out\build"   # 最终可运行文件
$objDir  = Join-Path $workDir "out\obj"     # 编译中间文件（运行时不需要）
$iconFile = Join-Path $workDir "icon\app.ico"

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

if (-not (Test-Path -LiteralPath $srcDir)) {
    throw "Cannot find source directory: $srcDir"
}
$srcFiles = @(Get-ChildItem -LiteralPath $srcDir -Recurse -Filter "*.cs" |
    Sort-Object FullName | Select-Object -ExpandProperty FullName)
if ($srcFiles.Count -eq 0) {
    throw "No .cs files found under $srcDir"
}

New-Item -ItemType Directory -Force -Path $outDir, $objDir | Out-Null

$outExe  = Join-Path $outDir "HalconMatchingApp.exe"
$pdbFile = Join-Path $objDir "HalconMatchingApp.pdb"

Write-Host "Using C# Compiler: $csc"
Write-Host "Using HalconDotNet: $halconDll"
Write-Host "Source files ($($srcFiles.Count)):"
$srcFiles | ForEach-Object { Write-Host "  $_" }

$iconArgs = @()
if (Test-Path -LiteralPath $iconFile) {
    $iconArgs = @("/win32icon:$iconFile")
    Write-Host "Using Icon: $iconFile"
}

& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /utf8output `
    /debug:pdbonly "/pdb:$pdbFile" `
    "/out:$outExe" `
    "/r:$halconDll" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    $iconArgs `
    $srcFiles

if ($LASTEXITCODE -ne 0) {
    throw "csc.exe compilation failed with exit code $LASTEXITCODE"
}

Copy-Item -LiteralPath $halconDll -Destination (Join-Path $outDir "halcondotnet.dll") -Force

Write-Host "Successfully built:"
Get-Item -LiteralPath $outExe, (Join-Path $outDir "halcondotnet.dll") | Select-Object Name, Length, LastWriteTime
