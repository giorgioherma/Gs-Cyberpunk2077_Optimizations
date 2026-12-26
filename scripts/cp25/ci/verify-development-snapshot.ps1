$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$release=(Resolve-Path 'publish/release').Path
$root=(Resolve-Path (Join-Path $release "G's Cyberpunk 2077 Optimization for v2.5")).Path
$guide=Join-Path $release 'GCO-INSTRUCTIONS.pdf'
$top=@(Get-ChildItem -LiteralPath $release -Force)
if ($top.Count -ne 2 -or !(Test-Path -LiteralPath $guide -PathType Leaf)) { throw 'Invalid portable snapshot topology' }
$build=Get-Content -LiteralPath (Join-Path $root 'BUILD-INFO.json') -Raw | ConvertFrom-Json
if (!$build.developmentSnapshot -or $build.readyForIntegratedPackage -ne $false -or
    $build.targetGame -ne '2.5' -or $build.sourceCommit -ne $env:GITHUB_SHA -or
    $build.githubRunId -ne $env:GITHUB_RUN_ID -or $build.privateDispatchAdmission -ne 'refused' -or
    $build.nativeRuntimeValidated -ne $false) { throw 'Incorrect snapshot status or provenance' }
& dotnet run --project tests/GTotalOptimizer.Core.Tests/GTotalOptimizer.Core.Tests.csproj -c Release -- --verify-cp25-bundle $root
if ($LASTEXITCODE -ne 0) { throw 'Final snapshot component verification failed' }
$files=@(Get-ChildItem -LiteralPath $root -File -Recurse -Force)
if (@($files | Where-Object { $_.Extension -ieq '.pdb' }).Count -ne 0) { throw 'CP2.5 production snapshot contains PDB files' }
$satellites=@($files | Where-Object {
    $_.Name.EndsWith('.resources.dll',[StringComparison]::OrdinalIgnoreCase) -and $_.Directory.Name -ne 'en'
})
if ($satellites.Count -ne 0) { throw "Non-English satellite resource assemblies remain: $($satellites.Count)" }
$inventory=@($files | ForEach-Object {
    [ordered]@{
        path=[IO.Path]::GetRelativePath($root,$_.FullName).Replace('\','/')
        bytes=$_.Length
        sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
})
$inventoryPath=Join-Path $env:RUNNER_TEMP 'cp25-owner/debug-symbols/production-package-inventory.json'
$inventory | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $inventoryPath -Encoding UTF8
function Test-ArtifactVisible([IO.FileInfo]$File,[string]$Base) {
    $relative=[IO.Path]::GetRelativePath($Base,$File.FullName).Replace('\','/')
    foreach ($segment in $relative.Split('/')) { if ($segment.StartsWith('.')) { return $false } }
    return $true
}
$hiddenFiles=@($files | Where-Object { !(Test-ArtifactVisible $_ $root) })
$hiddenPaths=@($hiddenFiles | ForEach-Object {
    [IO.Path]::GetRelativePath($root,$_.FullName).Replace('\','/')
} | Sort-Object)
$expectedHiddenPaths=@(
    'runtime/shared/Microsoft.NETCore.App/10.0.16/.version',
    'runtime/shared/Microsoft.WindowsDesktop.App/10.0.16/.version'
) | Sort-Object
if (($hiddenPaths -join ',') -cne ($expectedHiddenPaths -join ',')) {
    throw "CP2.5 hidden-file projection changed: $($hiddenPaths -join ', ')"
}
$artifactFiles=@($files | Where-Object { Test-ArtifactVisible $_ $root })
if ($artifactFiles.Count -ne 452) { throw "CP2.5 artifact inventory mismatch: expected 452 visible app files, found $($artifactFiles.Count)" }
$artifactInventory=@($artifactFiles | ForEach-Object {
    [ordered]@{
        path=[IO.Path]::GetRelativePath($root,$_.FullName).Replace('\','/')
        bytes=$_.Length
        sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
})
$artifactInventoryPath=Join-Path $env:RUNNER_TEMP 'cp25-owner/debug-symbols/artifact-package-inventory.json'
$artifactInventory | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $artifactInventoryPath -Encoding UTF8
Write-Host "CP2.5 package staging inventory recorded: $($files.Count) files; exact artifact projection excludes $($hiddenFiles.Count) known .version markers"
$archiveBytes=(($artifactFiles | Measure-Object -Property Length -Sum).Sum)+(Get-Item -LiteralPath $guide).Length
Write-Host "PASS CP2.5 artifact inventory: 452 app files + guide; $archiveBytes uncompressed bytes; 221 non-English satellites and 7 PDBs removed"
$forbidden=@('Cyberpunk2077.exe','RED4ext.dll','cyberpunk2077_addresses.json','scc.exe','scc_lib.dll','scc.dll','final.redscripts','CP25-runtime-fixture.zip','CP25-private-SCC-fixture.zip','verified-inputs.json')
if (@($files | Where-Object { $_.Name -in $forbidden -or $_.FullName -match '[\\/](?:\.git|\.cp25-runtime)[\\/]' }).Count -ne 0) {
    throw 'Private or external game/compiler fixture in distribution'
}
if (@($files | Where-Object { $_.Name -eq 'coreclr.dll' }).Count -ne 1) { throw 'Duplicate CLR in snapshot' }
if (@(Get-ChildItem -LiteralPath (Join-Path $root 'RESULTS') -Force).Count -ne 0) { throw 'Test capture data leaked into snapshot' }
$manifest=Join-Path $root 'components/manifest.json'
$metadata=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
$pins=(Import-PowerShellDataFile -LiteralPath 'integrations/three-profiler-test/Cet-PackagePins.psd1').Cp25
$engine=$metadata.analysisTools | Where-Object { $_.id -eq 'cet-resolver' }
if ($engine.nativeSourceCommit -ne $pins.EngineNativeSource -or
    $engine.nativeOwnerCiRun -ne [long]$pins.EngineNativeRun -or
    $engine.nativeOwnerArtifactId -ne [long]$pins.EngineNativeArtifact -or
    $engine.nativeSha256 -ne $pins.EngineNativeDllSha256 -or
    $engine.correctedProfilerDispatchCandidate -ne $true -or
    $engine.correctedProfilerSha256 -ne $pins.CetNativeDllSha256 -or
    $build.correctedProfilerDispatchCandidate -ne $true -or
    $build.correctedProfilerSha256 -ne $pins.CetNativeDllSha256) { throw 'Corrected profiler native candidate provenance mismatch' }
$enginePath=Join-Path $root 'components/cet-resolver/app/runtime/native/G-Engine.dll'
if ((Get-FileHash -LiteralPath $enginePath -Algorithm SHA256).Hash.ToLowerInvariant() -ne $pins.EngineNativeDllSha256) {
    throw 'G-Engine package DLL identity mismatch'
}
Write-Host 'PASS exact new G-Engine and matched corrected profiler candidate identity'
if ($metadata.controllerPayload.sourceCommit -ne $pins.ControllerNativeSource -or
    $metadata.controllerPayload.ciRun -ne [long]$pins.ControllerNativeRun -or
    $metadata.controllerPayload.dllSha256 -ne $pins.ControllerNativeDllSha256 -or
    $metadata.controllerPayload.runtimeValidated -ne $false -or
    $metadata.controllerPayload.dllPath -ne 'components/cet-resolver/app/runtime/native/G-Controller.dll' -or
    $metadata.controllerPayload.iniPath -ne 'components/cet-resolver/app/runtime/native/G-Controller.ini') { throw 'G-Controller package provenance missing or invalid' }
if (Test-Path -LiteralPath (Join-Path $root 'G-Controller.zip')) { throw 'Redundant root controller archive' }
foreach ($entry in @(@{path=$metadata.controllerPayload.dllPath; hash=$metadata.controllerPayload.dllSha256},@{path=$metadata.controllerPayload.iniPath; hash=$metadata.controllerPayload.iniSha256})) {
    if ((Get-FileHash -LiteralPath (Join-Path $root $entry.path) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $entry.hash) { throw 'G-Controller component hash mismatch' }
}
& dotnet run --project tests/GTotalOptimizer.Core.Tests/GTotalOptimizer.Core.Tests.csproj -c Release -- --verify-controller-payload $root
if ($LASTEXITCODE -ne 0) { throw 'G-Controller bundled game payload contract failed' }
$env:DOTNET_ROOT_X64=Join-Path $root 'runtime'
$env:DOTNET_ROOT=$env:DOTNET_ROOT_X64
$env:DOTNET_MULTILEVEL_LOOKUP='0'
function Invoke-Verified([string]$relative,[string]$argument) {
    $info=[System.Diagnostics.ProcessStartInfo]::new()
    $info.FileName=Join-Path $root $relative
    $info.ArgumentList.Add($argument)
    $info.WorkingDirectory=$env:RUNNER_TEMP
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    $process=[System.Diagnostics.Process]::Start($info)
    try {
        $stdout=$process.StandardOutput.ReadToEndAsync()
        $stderr=$process.StandardError.ReadToEndAsync()
        if (!$process.WaitForExit(90000)) { $process.Kill($true); throw "Packaged process timed out: $relative" }
        $out=$stdout.GetAwaiter().GetResult()
        $err=$stderr.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw "Packaged process failed: $relative ($($process.ExitCode)) $err $out" }
        return $out
    } finally { $process.Dispose() }
}
$check=(Invoke-Verified 'app/G-Total-Optimizer.App.exe' '--verify-package') | ConvertFrom-Json
if (!$check.ok -or $check.root -ne $root -or $check.manifest -ne $manifest) { throw 'Shipped GCO apphost failed package identity' }
foreach ($owner in @('components/cet/G-CET-Runtime-Profiler.exe','components/grsp/G-REDscript-Profiler.exe')) {
    if ((Invoke-Verified $owner '--help') -notmatch '--install') { throw "Actual owner launcher CLI missing: $owner" }
}
$bridge=Join-Path $root 'app/mo2/gco_mo2_bridge.py'
if ((Get-FileHash -LiteralPath $bridge).Hash -ne (Get-FileHash -LiteralPath 'integrations/mo2/gco_mo2_bridge.py').Hash) { throw 'Packaged MO2 bridge differs from source' }
$versionMarkers=@(
    (Join-Path $root 'runtime/shared/Microsoft.NETCore.App/10.0.16/.version'),
    (Join-Path $root 'runtime/shared/Microsoft.WindowsDesktop.App/10.0.16/.version')
)
$markerBytes=@{}
foreach ($marker in $versionMarkers) {
    if (!(Test-Path -LiteralPath $marker -PathType Leaf)) { throw "Official runtime marker missing before package projection probe: $marker" }
    $markerBytes[$marker]=[IO.File]::ReadAllBytes($marker)
}
try {
    foreach ($marker in $versionMarkers) { Remove-Item -LiteralPath $marker -Force }
    $runtimeList=& (Join-Path $root 'runtime/dotnet.exe') --list-runtimes
    if ($LASTEXITCODE -ne 0 -or
        -not ($runtimeList | Where-Object { $_ -like 'Microsoft.NETCore.App 10.0.16 *' }) -or
        -not ($runtimeList | Where-Object { $_ -like 'Microsoft.WindowsDesktop.App 10.0.16 *' })) {
        throw "CP2.5 artifact-projected private runtime failed host discovery without dot-prefixed markers: $($runtimeList -join '; ')"
    }
    $markerlessCheck=(Invoke-Verified 'app/G-Total-Optimizer.App.exe' '--verify-package') | ConvertFrom-Json
    if (!$markerlessCheck.ok -or $markerlessCheck.root -ne $root -or $markerlessCheck.manifest -ne $manifest) {
        throw 'Packaged GCO apphost failed without dot-prefixed runtime markers'
    }
    if ((Invoke-Verified 'app/G-Total-Optimizer.App.exe' '--verify-wpf-function') -notmatch 'PASS packaged WPF functional contracts') {
        throw 'Packaged WPF functional contract failed without dot-prefixed runtime markers'
    }
    foreach ($owner in @('components/cet/G-CET-Runtime-Profiler.exe','components/grsp/G-REDscript-Profiler.exe')) {
        if ((Invoke-Verified $owner '--help') -notmatch '--install') { throw "Owner launcher failed without dot-prefixed runtime markers: $owner" }
    }
    Write-Host 'PASS actual package runtime discovery, GCO apphost, WPF and owner launchers with both hidden .version markers absent'
} finally {
    for ($i=0; $i -lt $versionMarkers.Count; $i++) {
        [IO.File]::WriteAllBytes($versionMarkers[$i],$markerBytes[$versionMarkers[$i]])
    }
}
Write-Host "PASS final snapshot actual GCO apphost and owner launchers from unrelated CWD; one CLR; exact MO2 bridge; no private fixture"
Write-Host "Snapshot manifest SHA256=$((Get-FileHash -LiteralPath $manifest -Algorithm SHA256).Hash.ToLowerInvariant())"
Write-Host "Snapshot inventory: $($artifactFiles.Count) artifact-visible app files, $($files.Count) staging files"
