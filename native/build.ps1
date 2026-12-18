# Builds native/win-x64/libwebpdecoder.dll from Google's official libwebp 1.6.0
# Windows x64 static library. The static library is /MT, and so is this DLL.
#Requires -Version 5
$ErrorActionPreference = "Stop"

$version = "1.6.0"
$sha256 = "48886F506B21F62E4661F0F4CBFCA19800897C385128E8902542D29A950C93F1"
$url = "https://storage.googleapis.com/downloads.webmproject.org/releases/webp/libwebp-$version-windows-x64.zip"
$root = $PSScriptRoot
$cache = Join-Path $root ".cache"
$zip = Join-Path $cache "libwebp-$version-windows-x64.zip"
$src = Join-Path $cache "libwebp-$version-windows-x64"
$outDir = Join-Path $root "win-x64"
$dll = Join-Path $outDir "libwebpdecoder.dll"

New-Item -ItemType Directory -Force -Path $cache, $outDir | Out-Null

if (-not (Test-Path $zip) -or (Get-FileHash $zip -Algorithm SHA256).Hash -ne $sha256) {
    Invoke-WebRequest -Uri $url -OutFile $zip
    $actual = (Get-FileHash $zip -Algorithm SHA256).Hash
    if ($actual -ne $sha256) {
        throw "libwebp archive hash $actual does not match $sha256"
    }
}

if (Test-Path $src) {
    Remove-Item $src -Recurse -Force
}
Expand-Archive $zip $cache

$lib = Join-Path $src "lib\libwebp.lib"
$include = Join-Path $src "include"
if (-not (Test-Path $lib)) {
    throw "libwebp.lib was not in the official archive"
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
$vcvars = & $vswhere -latest -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find "VC\Auxiliary\Build\vcvars64.bat" | Select-Object -First 1
if (-not $vcvars) {
    throw "vcvars64.bat was not found"
}

$bridge = Join-Path $root "webp-bridge.c"
$obj = Join-Path $cache "webp-bridge.obj"
$implib = Join-Path $cache "libwebpdecoder.lib"
$cmd = "call `"$vcvars`" >nul && cl /nologo /TC /O2 /MT /W3 /I `"$include`" /c `"$bridge`" /Fo`"$obj`" && link /nologo /DLL /OUT:`"$dll`" /IMPLIB:`"$implib`" /OPT:REF /OPT:ICF `"$obj`" `"$lib`""
cmd /c $cmd
if ($LASTEXITCODE -ne 0) {
    throw "libwebpdecoder.dll build failed ($LASTEXITCODE)"
}

Write-Output "Built $dll"
