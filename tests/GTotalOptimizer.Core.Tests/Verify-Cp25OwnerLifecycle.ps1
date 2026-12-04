param([Parameter(Mandatory=$true)][string]$Work,[string]$PreparedPackageRoot='')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
function Assert($Condition,[string]$Message) { if (!$Condition) { throw $Message } }
function Hash([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
function InvokeOwner([string]$Dll,[string]$Action,[string]$Game,[bool]$ExpectSuccess=$true,[string[]]$Extra=@()) {
    $out=& dotnet $Dll "--$Action" --game $Game --json @Extra 2>&1
    $code=$LASTEXITCODE
    if ($ExpectSuccess) {
        if ($code -ne 0) { throw "Owner $Action failed: $out" }
        return ($out -join "`n") | ConvertFrom-Json
    }
    if ($code -eq 0) { throw "Owner $Action unexpectedly accepted: $out" }
    return ($out -join "`n")
}
function PublishOwner([string]$Project,[string]$Destination) {
    & dotnet publish $Project -c Release -r win-x64 --self-contained false -p:PublishSingleFile=false -p:PublishTrimmed=false -o $Destination
    if ($LASTEXITCODE -ne 0) { throw "Owner publish failed: $Project" }
    Assert (!(Test-Path (Join-Path $Destination 'coreclr.dll'))) 'Duplicate managed runtime'
}
if ($PreparedPackageRoot) {
    $cet=Join-Path $PreparedPackageRoot 'components/cet'
    $grsp=Join-Path $PreparedPackageRoot 'components/grsp'
    $resolver=Join-Path $PreparedPackageRoot 'components/cet-resolver/app'
} else {
    $cet=Join-Path $Work 'cet'; $grsp=Join-Path $Work 'grsp'
    $resolver=Join-Path $Work 'resolver/app'
    PublishOwner 'components/cet/src/G.CETProfiler.App/G.CETProfiler.App.csproj' "$cet/app"
    PublishOwner 'components/grsp/manager/GRedscriptProfiler.Manager.csproj' "$grsp/app"
    PublishOwner 'components/cet/src/G.CETResolver.App/G.CETResolver.App.csproj' $resolver
}
$cetDll="$cet/app/G-CET-Runtime-Profiler.App.dll"; $grDll="$grsp/app/G-REDscript-Profiler.App.dll"
Assert (Test-Path "$resolver/knowledge/semantic-library.json") 'CET source-owned Resolver assets missing'
$env:G_CET_PROFILER_PACKAGE_ROOT=$cet
$env:G_REDSCRIPT_PROFILER_PACKAGE_ROOT=$grsp
$env:GCO_COMPONENT_RESULTS_ROOT="$Work/results"
$game="$Work/disposable-game"
$plugins="$game/bin/x64/plugins"; $live="$plugins/cyber_engine_tweaks.asi"
$cetRoot="$plugins/cyber_engine_tweaks"; $grData="$game/red4ext/plugins/G-REDscript-Profiler"; $grLive="$game/red4ext/plugins/G-REDscript-Profiler.dll"
New-Item -ItemType Directory -Force $cetRoot,"$game/red4ext/plugins" | Out-Null
# Inert existence-only fixture; NEVER launch this file or any profiler DLL.
[IO.File]::WriteAllText("$game/bin/x64/Cyberpunk2077.exe",'INERT OWNER MANAGER FIXTURE')
[IO.File]::WriteAllText("$cetRoot/unrelated.txt",'preserve')
Copy-Item "$Work/official.asi" $live
$official=Hash $live; $cetNative=Hash "$cet/payload/cyber_engine_tweaks.PROFILER.dll"; $grNative=Hash "$grsp/payload/G-REDscript-Profiler.dll"
$cm=Get-Content "$cet/MANIFEST.json" -Raw | ConvertFrom-Json
Assert ($cm.targetCET.version -eq '1.38.1') 'Wrong CET version'
# Refuse a preexisting exact native profiler; preserve unmanaged files.
Copy-Item "$cet/payload/cyber_engine_tweaks.PROFILER.dll" $live -Force
[IO.File]::WriteAllText("$cetRoot/CET_Runtime_Profile_Markers.csv",'UNMANAGED')
$refusal=InvokeOwner $cetDll 'install' $game $false @('--core-only')
Assert ($refusal -match 'Preexisting unmanaged profiler') 'CET preexisting refusal reason'
Assert ((Hash $live) -eq $cetNative) 'CET refusal changed original ASI'
Assert ((Get-Content "$cetRoot/CET_Runtime_Profile_Markers.csv" -Raw) -eq 'UNMANAGED') 'CET refusal removed unowned data'
Remove-Item "$cetRoot/CET_Runtime_Profile_Markers.csv"
Copy-Item "$Work/official.asi" $live -Force
# Negative payload admission before mutation.
Copy-Item "$cet/payload/cyber_engine_tweaks.PROFILER.dll" "$Work/cet-backup.dll"
[IO.File]::AppendAllText("$cet/payload/cyber_engine_tweaks.PROFILER.dll",'tampered')
$null=InvokeOwner $cetDll 'install' $game $false @('--core-only')
Assert ((Hash $live) -eq $official) 'Tampered CET payload changed game'
Copy-Item "$Work/cet-backup.dll" "$cet/payload/cyber_engine_tweaks.PROFILER.dll" -Force
$state=InvokeOwner $cetDll 'install' $game $true @('--core-only')
Assert ($state.Managed -and $state.cet -eq 'PROFILER_ACTIVE') 'CET install status incorrect'
Assert ((Hash $live) -eq $cetNative) 'CET install bytes mismatch'
[IO.File]::WriteAllText("$cetRoot/CET_Runtime_Profile_Markers.csv",'CAPTURE_START')
$null=InvokeOwner $cetDll 'collect' $game $false
Assert (Test-Path "$cetRoot/CET_Runtime_Profile_Markers.csv") 'Incomplete CET output was consumed'
$null=InvokeOwner $cetDll 'restore' $game
Assert ((Hash $live) -eq $official) 'CET original ASI not restored'
Assert (!(Test-Path "$plugins/.cet_runtime_profiler")) 'CET state retained unexpectedly'
Assert (!(Test-Path "$cetRoot/CET_Runtime_Profile_Markers.csv")) 'Incomplete CET data not discarded by restore'
Assert ((Get-Content "$cetRoot/unrelated.txt" -Raw) -eq 'preserve') 'Unrelated CET file changed'
Write-Host 'PASS actual CET manager: exact official admission, preexisting refusal, tampered payload refusal, incomplete capture refusal, original-byte restore'
# GRSP preexisting DLL and stale-data refusal.
Copy-Item "$grsp/payload/G-REDscript-Profiler.dll" $grLive
$null=InvokeOwner $grDll 'install' $game $false
Assert ((Hash $grLive) -eq $grNative) 'GRSP refusal altered preexisting DLL'
Remove-Item $grLive
New-Item -ItemType Directory -Force $grData | Out-Null
[IO.File]::WriteAllText("$grData/foreign.txt",'foreign')
$null=InvokeOwner $grDll 'install' $game $false
Assert ((Get-Content "$grData/foreign.txt" -Raw) -eq 'foreign') 'GRSP stale data was overwritten'
Remove-Item "$grData/foreign.txt"
Copy-Item "$grsp/payload/G-REDscript-Profiler.dll" "$Work/grsp-backup.dll"
[IO.File]::AppendAllText("$grsp/payload/G-REDscript-Profiler.dll",'tampered')
$null=InvokeOwner $grDll 'install' $game $false
Assert (!(Test-Path $grLive)) 'Tampered GRSP payload was installed'
Copy-Item "$Work/grsp-backup.dll" "$grsp/payload/G-REDscript-Profiler.dll" -Force
$null=InvokeOwner $grDll 'install' $game
$marker="$grData/CP25-EXPERIMENTAL-ALLOW.txt"
Assert ((Get-Content $marker -Raw) -ceq 'I_ACCEPT_UNVERIFIED_CP25_ABI') 'GRSP marker mismatch'
Assert ((Hash $grLive) -eq $grNative) 'GRSP installed payload mismatch'
$status=(InvokeOwner $grDll 'status' $game).result
Assert ($status.State -eq 'INSTALLED_CURRENT') 'GRSP not ready after managed install'
$capture="$grData/RESULTS/Capture_0001_CI_1796177007418"
New-Item -ItemType Directory -Force $capture | Out-Null
[IO.File]::WriteAllText("$capture/GRSP_Summary.csv","metric,value`nfixture,1`n")
[IO.File]::WriteAllText("$capture/GRSP_Status.txt",'inert fixture')
$null=InvokeOwner $grDll 'collect' $game $false
Assert (Test-Path "$capture/GRSP_Summary.csv") 'Incomplete GRSP output was consumed'
[IO.File]::WriteAllText("$capture/GCO-F11-Complete.flag",'WRONG')
$null=InvokeOwner $grDll 'collect' $game $false
[IO.File]::WriteAllText("$capture/GCO-F11-Complete.flag","F11_STOP`n")
$raw=Hash "$capture/GRSP_Summary.csv"
$collected=(InvokeOwner $grDll 'collect' $game).result
$archived=@(Get-ChildItem -LiteralPath $collected.path -Recurse -File -Filter 'GRSP_Summary.csv')
Assert ($archived.Count -eq 1 -and (Hash $archived[0].FullName) -eq $raw) 'GRSP copy-verify archive mismatch'
Assert (!(Test-Path $capture)) 'Collected GRSP source retained'
[IO.File]::WriteAllText($marker,'tampered')
$status=(InvokeOwner $grDll 'status' $game).result
Assert ($status.State -eq 'MANAGED_ADMISSION_MISSING') 'GRSP tampered marker was accepted'
$null=InvokeOwner $grDll 'restore' $game
Assert (!(Test-Path $grLive) -and !(Test-Path $marker)) 'GRSP restore did not clean owned scope'
Assert (@(Get-ChildItem -Force $grData).Count -eq 0) 'GRSP managed state not cleared'
Assert (Test-Path $collected.path) 'GRSP restore destroyed collected archive'
Write-Host 'PASS actual GRSP manager: preexisting and tamper refusal, marker lifecycle, strict F11, copy-verify-delete and recovery'
