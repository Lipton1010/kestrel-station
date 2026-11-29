# Repackage using the official b11960 Windows x64 CPU archive: https://github.com/ggml-org/llama.cpp/releases/tag/b11960
# Regenerate a validated GGUF adapter from D:\AI_Models\LFM3-1.7B\Kestrel-LoRA-v2 (v1 retained for rollback)
# using the matching b11960 convert_lora_to_gguf.py with --base D:\AI_Models\LFM3-1.7B\BF16 --outtype bf16.
# Supply the extracted runtime, its llama.cpp MIT LICENSE file, the converted adapter and its verified SHA-256.
# Selected v2 GGUF: D:\AI_Models\LFM3-1.7B\Kestrel-LoRA-v2\adapter.gguf; SHA-256 3e2964fa5f2c2e7c41baaadcb0471c66669b3fafe1c98e7862d30a53e8d0ecec.
# Example: .\package-tutor.ps1 -RuntimeDirectory D:\path\llama-b11960 -LlamaLicensePath D:\path\llama.cpp-b11960\LICENSE -AdapterPath D:\path\adapter.gguf -AdapterSha256 <verified-hash>
param(
    [Parameter(Mandatory)][string]$RuntimeDirectory,
    [Parameter(Mandatory)][string]$LlamaLicensePath,
    [Parameter(Mandatory)][string]$AdapterPath,
    [Parameter(Mandatory)][string]$AdapterSha256,
    [string]$Destination = (Join-Path $PSScriptRoot '..\Kestrel Station\tutor')
)
$ErrorActionPreference = 'Stop'
$runtime = [IO.Path]::GetFullPath($RuntimeDirectory)
$adapter = (Resolve-Path -LiteralPath $AdapterPath).Path
$license = (Resolve-Path -LiteralPath $LlamaLicensePath).Path
$model = 'D:\AI_Models\LFM3-1.7B\LFM3-1.7B-BF16.gguf'
$Destination = [IO.Path]::GetFullPath($Destination)
if ([IO.Path]::GetPathRoot($Destination) -ne [IO.Path]::GetPathRoot($model) -or [IO.Path]::GetPathRoot($Destination) -ne [IO.Path]::GetPathRoot($adapter)) { throw 'Model, adapter and destination must be on the same volume for hardlinks.' }
if ((Get-FileHash -LiteralPath $model).Hash -ne '036A05BD810652948C8EBF47F7A5AD6C4CC22AECFF1B3CBB50B4A272A0823084') { throw 'Shared BF16 model hash differs.' }
if ((Get-FileHash -LiteralPath $adapter).Hash -ne $AdapterSha256) { throw 'Adapter hash differs from the validated value.' }
$version = & (Join-Path $runtime 'llama-server.exe') --version 2>&1 | Out-String
if ($version -notmatch 'build 11960') { throw 'Expected the official llama.cpp b11960 CPU runtime.' }
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$files = @('llama-server.exe','llama-server-impl.dll','llama-common.dll','llama.dll','ggml.dll','ggml-base.dll','libomp.dll','mtmd.dll','LICENSE-LLVM-OpenMP')
$files += @(Get-ChildItem -LiteralPath $runtime -Filter 'ggml-cpu*.dll' | ForEach-Object Name)
foreach ($name in $files) { Copy-Item -LiteralPath (Join-Path $runtime $name) -Destination (Join-Path $Destination $name) -Force }
Copy-Item -LiteralPath $license -Destination (Join-Path $Destination 'LICENSE-llama.txt') -Force
Copy-Item -LiteralPath 'D:\AI_Models\LFM3-1.7B\LICENSE' -Destination (Join-Path $Destination 'LICENSE-LFM.txt') -Force
foreach ($entry in @(@('model.gguf',$model), @('adapter.gguf',$adapter))) {
    $target = Join-Path $Destination $entry[0]; $source = $entry[1]
    if (Test-Path -LiteralPath $target) {
        if ((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $source).Hash) { throw "Existing $target differs; choose a fresh destination." }
    } else { New-Item -ItemType HardLink -Path $target -Target $source | Out-Null }
}



