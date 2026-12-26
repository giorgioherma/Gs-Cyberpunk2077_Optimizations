param(
    [Parameter(Mandatory=$true)][string]$FixtureZip,
    [Parameter(Mandatory=$true)][string]$PackageRoot
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$FixtureZip=(Resolve-Path -LiteralPath $FixtureZip -ErrorAction Stop).Path
$PackageRoot=(Resolve-Path -LiteralPath $PackageRoot -ErrorAction Stop).Path
$work=Join-Path $env:RUNNER_TEMP ('gco-profiler-report-'+[Guid]::NewGuid().ToString('N'))
$game=Join-Path $work 'game'
$sessionCopy=$null
try {
    New-Item -ItemType Directory -Force -Path $game | Out-Null
    $source=Join-Path $work 'fixture'
    Expand-Archive -LiteralPath $FixtureZip -DestinationPath $source -Force
    $indexes=@(Get-ChildItem -LiteralPath $source -Recurse -File -Filter 'collection.json')
    if($indexes.Count -ne 1) {
        throw 'Public GCO fixture must contain exactly one indexed collection.'
    }
    $original=$indexes[0].Directory.FullName
    $historicalIndexPath=$indexes[0].FullName
    $historicalIndexBytes=[System.IO.File]::ReadAllBytes($historicalIndexPath)
    $historicalIndexHash=[Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($historicalIndexBytes)).ToLowerInvariant()
    $historical=Get-Content -LiteralPath $historicalIndexPath -Raw | ConvertFrom-Json -Depth 70
    if([string]$historical.SessionId -notmatch '^[a-fA-F0-9]{32}$' -or
       $null -eq $historical.Cet -or $null -eq $historical.Redscript -or
       $null -eq $historical.FrameTimeEvidence) {
        throw 'The preserved source capture lacks complete indexed profiler payloads.'
    }
    $manifestPath=Join-Path $PackageRoot 'components/manifest.json'
    if(!(Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw 'The prepared CP2.5 package manifest is missing.'
    }
    $packageManifestHash=(Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if($packageManifestHash -notmatch '^[0-9a-f]{64}$') {
        throw 'The prepared CP2.5 package manifest hash is invalid.'
    }

    # Build a new disposable CP2.5 test capture. The archived capture and its
    # historical collection.json remain untouched; only its independently
    # indexed profiler payloads are copied into a fresh test-owned session.
    $id=[Guid]::NewGuid().ToString('N')
    $results=Join-Path $PackageRoot 'RESULTS'
    New-Item -ItemType Directory -Force -Path $results | Out-Null
    $sessionCopy=Join-Path $results ('GCO-Capture-'+$id)
    if(Test-Path -LiteralPath $sessionCopy) {
        throw 'Synthetic report fixture refuses to overwrite an existing session.'
    }
    Copy-Item -LiteralPath $original -Destination $sessionCopy -Recurse -ErrorAction Stop
    # Historical Reports are derived from the source session and cannot be reused
    # for the synthetic session ID. Keep only the indexed owner and frame inputs.
    $historicalReports=Join-Path $sessionCopy 'Reports'
    if(Test-Path -LiteralPath $historicalReports -PathType Container) {
        Remove-Item -LiteralPath $historicalReports -Recurse -Force -ErrorAction Stop
    }
    # Fresh synthetic IDs use the legacy flat owner-folder names resolved by
    # CollectedCaptureStore. Convert only the disposable copy from the
    # historical dated layout; profiler payload bytes remain untouched.
    foreach($mapping in @(@('G-CET','CET'),@('G-RED','REDscript'),@('G-REDscript','REDscript'))) {
        $from=Join-Path $sessionCopy $mapping[0]
        $to=Join-Path $sessionCopy $mapping[1]
        if(Test-Path -LiteralPath $from -PathType Container) {
            if(Test-Path -LiteralPath $to) {
                throw 'Synthetic report fixture found conflicting owner folder layouts.'
            }
            Move-Item -LiteralPath $from -Destination $to -ErrorAction Stop
        }
    }
    $index=Get-Content -LiteralPath (Join-Path $sessionCopy 'collection.json') -Raw | ConvertFrom-Json -Depth 70
    $historicalTarget=$null
    if($null -ne $historical.PSObject.Properties['TargetGame']) {$historicalTarget=[string]$historical.TargetGame}
    $historicalManifest=$null
    if($null -ne $historical.PSObject.Properties['PackageManifestSha256']) {$historicalManifest=[string]$historical.PackageManifestSha256}
    $provenance=[ordered]@{
        fixtureKind='synthetic-cp25-profiler-report'
        sourceCaptureArchive=[System.IO.Path]::GetFileName($FixtureZip)
        sourceCollectionIndexSha256=$historicalIndexHash
        sourceSessionId=[string]$historical.SessionId
        sourceTargetGame=$historicalTarget
        sourcePackageManifestSha256=$historicalManifest
        sourceProfilerPayloadsPreserved=$true
        sourceFrameTimeEvidenceSha256=[string]$historical.FrameTimeEvidence.Sha256
        syntheticSessionId=$id
        syntheticTargetGame='2.5'
        targetPackageManifestSha256=$packageManifestHash
    }
    $provenancePath=Join-Path $work 'synthetic-fixture-provenance.json'
    $provenance | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $provenancePath -Encoding utf8

    $index.SessionId=$id
    $index.GameRoot=$game
    if($null -eq $index.PSObject.Properties['TargetGame']) {
        $index | Add-Member -NotePropertyName 'TargetGame' -NotePropertyValue '2.5'
    } else {$index.TargetGame='2.5'}
    if($null -eq $index.PSObject.Properties['PackageManifestSha256']) {
        $index | Add-Member -NotePropertyName 'PackageManifestSha256' -NotePropertyValue $packageManifestHash
    } else {$index.PackageManifestSha256=$packageManifestHash}
    $index.CollectionAttempted=$true
    $index.Restored=$false
    $index.FrameTimeCsv=Join-Path $sessionCopy (
        ([string]$index.FrameTimeEvidence.Path).Replace('/',[System.IO.Path]::DirectorySeparatorChar))
    $index | ConvertTo-Json -Depth 70 | Set-Content -LiteralPath (
        Join-Path $sessionCopy 'collection.json') -Encoding utf8
    # Seed obsolete derived output for this same session. Production must
    # regenerate it from the sealed raw profiler inputs and omit Resolver data.
    $legacyReports=Join-Path $sessionCopy 'Reports'
    New-Item -ItemType Directory -Force -Path $legacyReports | Out-Null
    @{
        schemaVersion='gco.profiler.report.v1'
        sessionId=$id
        presentMonFrameCount=1
        cetResolverInput='CET/CET_Resolver_Input.json'
    } | ConvertTo-Json | Set-Content -LiteralPath (
        Join-Path $legacyReports 'GCO_Profiler_Report.json') -Encoding utf8
    '<html><body>legacy report</body></html>' | Set-Content -LiteralPath (
        Join-Path $legacyReports 'GCO_Profiler_Report.html') -Encoding utf8

    # Execute the shipped report implementation, not a second compilation of Core.
    $project='tests/GTotalOptimizer.Core.Tests/GTotalOptimizer.Core.Tests.csproj'
    $harness=Join-Path $work 'harness'
    & dotnet build $project --configuration Release --output $harness
    if($LASTEXITCODE -ne 0){throw 'Report harness build failed.'}
    $packagedCore=Join-Path $PackageRoot 'app/GTotalOptimizer.Core.dll'
    $harnessCore=Join-Path $harness 'GTotalOptimizer.Core.dll'
    Copy-Item -LiteralPath $packagedCore -Destination $harnessCore -Force -ErrorAction Stop
    if((Get-FileHash -LiteralPath $packagedCore -Algorithm SHA256).Hash -ne
       (Get-FileHash -LiteralPath $harnessCore -Algorithm SHA256).Hash){
        throw 'Report harness is not executing exact packaged Core bytes.'
    }
    $output=@(& dotnet (Join-Path $harness 'GTotalOptimizer.Core.Tests.dll') --stage5-profiler-report $PackageRoot $game $id 2>&1)
    if($LASTEXITCODE -ne 0) {
        # Keep the exception type and managed stack frames so a producer-side
        # report failure can be traced to CET, GRSP, or GCO without exposing
        # captured report contents. The underlying owner data remains private.
        $errors=@($output | ForEach-Object {[string]$_} |
            Where-Object {$_ -match 'Exception:|Unhandled exception|^\s+at |^FAIL ' } |
            Select-Object -First 12)
        $message=$errors -join ' | '
        foreach($private in @($work,$PackageRoot,$game,$sessionCopy)){
            $message=$message.Replace($private,'[PATH]')
        }
        $message=[regex]::Replace($message,'[A-Za-z]:\\\\[^:\r\n]*','[PATH]')
        if($message.Length -gt 1600){$message=$message.Substring(0,1600)}
        throw ('Real-source independent PresentMon report failed: '+$message)
    }
    $proof=@($output | Where-Object {
        [string]$_ -like 'PASS GCO real CET+GRSP+PresentMon profiler report:*'
    })
    if($proof.Count -ne 1) {
        throw 'Production report did not verify native CET, GRSP and genuine PresentMon.'
    }
    $reportFolder=Join-Path $sessionCopy 'Reports'
    $json=Get-Content -LiteralPath (Join-Path $reportFolder 'GCO_Profiler_Report.json') -Raw |
        ConvertFrom-Json -Depth 70
    if([int]$json.presentMonFrameCount -ne [int]$index.PresentMonAlignedFrames -or
        $json.frameEvidence.provider -ne 'PRESENTMON_2_6' -or
        $json.frameEvidence.source -ne [string]$index.FrameTimeEvidence.Path -or
        $json.frameEvidence.chronologyFile -ne 'GCO-PresentMon-Frames.v1.json' -or
        @($json.timeline | Where-Object {$null -ne $_.presentIntervalMaxMs}).Count -lt 2) {
        throw 'Consolidated profiler report does not preserve authentic indexed PresentMon evidence.'
    }
    # New readable digest must be sourced from both native summaries, and
    # its two graph modes must coexist without changing the chronology.
    if($null -eq $json.digest -or
       $json.digest.relativeWorkloadDomainsNotAdditive -ne $true -or
       $json.digest.timeCoincidenceDoesNotProveCausation -ne $true -or
       [double]$json.digest.cetMeasuredExclusiveMsPerSecond -le 0 -or
       [double]$json.digest.redscriptExclusiveInstrumentedMsPerSecond -le 0 -or
       @($json.digest.cetTopOwners).Count -lt 1 -or
       @($json.digest.redscriptTopOwners).Count -lt 1 -or
       @($json.digest.cetCallbackFamilies).Count -lt 1 -or
       @($json.digest.redscriptTopFunctions).Count -lt 1 -or
       @($json.digest.worstPresentWindows).Count -lt 1 -or
       @($json.spikeMarkers).Count -lt 1) {
       throw 'GCO side-by-side native profiler digest or spike evidence missing.'
    }
    $htmlReport=Get-Content -LiteralPath (Join-Path $reportFolder 'GCO_Profiler_Report.html') -Raw
    if($json.PSObject.Properties.Name -contains 'cetResolverInput' -or
       $htmlReport.Contains('CET Resolver input')) {
       throw 'Combined report must not depend on or expose resolver handoff data.'
    }
    foreach($phrase in @(
        'Which mods are doing the work?',
        'What is keeping them busy?',
        'Runtime pressure and health',
        'Notable moments on the shared timeline',
        'Combined timeline',
        'Three synchronized tracks',
        'role="tablist" aria-label="Timeline graph selection"',
        'id="combined" role="tab" aria-controls="panel-combined" aria-selected="true"',
        'id="tracks" role="tab" aria-controls="panel-tracks" aria-selected="false"',
        'id="panel-combined" role="tabpanel" aria-labelledby="combined"',
        'id="panel-tracks" role="tabpanel" aria-labelledby="tracks" tabindex="0" hidden',
        'currentPanel.appendChild(canvas)',
        'panel.hidden=!active',
        'setMode(next,true)',
        'RELATIVE TO EACH VISIBLE SERIES PEAK',
        'const data=',
        'spikes=',
        'source-owned profiler reports'
    )) {
        if(!$htmlReport.Contains($phrase)){
            throw ('GCO digest visualization is missing a required section: '+$phrase)
        }
    }
    if($htmlReport.Contains('__DIGEST__') -or
       $htmlReport.Contains('__TIMELINE__') -or
       $htmlReport.Contains('__SPIKES__')) {
       throw 'GCO report has unexpanded template variables.'
    }
    # Only current report JSON receives new derived digest fields.
    # The preserved original native CET and GRSP summaries stay unchanged.
    # Native frame-start attribution is sparse. Never present an unobserved
    # GRSP 50ms window as an instrumented 0ms execution measurement.
    if(@($json.timeline | Where-Object {
        [int]$_.redscriptNativeFrames -eq 0 -and
        $null -ne $_.redscriptExclusiveInstrumentedMs
    }).Count -ne 0 -or
       @($json.timeline | Where-Object {
           [int]$_.redscriptNativeFrames -gt 0 -and
           $null -ne $_.redscriptExclusiveInstrumentedMs
       }).Count -lt 2) {
       throw 'GCO REDscript timeline confused unobserved frames with measured work.'
    }
    # Keep the verified GCO-owned per-present QPC chronology beside the
    # report so the graph remains independently inspectable. This derived
    # evidence never changes the sealed capture or release ZIP.
    $framePath=Join-Path $reportFolder 'GCO-PresentMon-Frames.v1.json'
    if (!(Test-Path -LiteralPath $framePath -PathType Leaf) -or
        (Get-FileHash -LiteralPath $framePath -Algorithm SHA256).Hash -ne $json.frameEvidence.chronologySha256) {
        throw 'Published chronology differs from actual staged CET owner input.'
    }
    $chronology=Get-Content -LiteralPath $framePath -Raw |
        ConvertFrom-Json -Depth 80
    $originalMon=Join-Path $sessionCopy ([string]$index.FrameTimeEvidence.Path).Replace('/',[System.IO.Path]::DirectorySeparatorChar)
    $frames=@($chronology.frames)
    if($chronology.schemaVersion -ne 'gco.presentmon.chronology.v1' -or
       $chronology.producer -ne 'GCO_PRESENTMON_2_6' -or
       $chronology.correlation -ne 'CET_GRSP_F11_INTERSECTION_VERIFIED' -or
       $chronology.sourceFile -ne [string]$index.FrameTimeEvidence.Path -or
       $chronology.sourceSha256 -ne (Get-FileHash -LiteralPath $originalMon -Algorithm SHA256).Hash -or
       ($frames.Count + @($chronology.rejectedFrames).Count) -ne [int]$index.PresentMonAlignedFrames -or
       $frames.Count -lt 2 -or
       [int]$chronology.sourceFrameCount -ne [int]$index.PresentMonAlignedFrames -or
       [long]$frames[0].presentQpc -ge [long]$frames[-1].presentQpc -or
       [double]$frames[0].intervalMs -le 0) {
        throw 'GRSP frame evidence is not identical to sealed genuine PresentMon chronology.'
    }
    if ([int]$json.frameEvidence.retainedFrameCount -ne $frames.Count -or
        [int]$json.frameEvidence.rejectedFrameCount -ne @($chronology.rejectedFrames).Count) {
        throw 'Combined report frame accounting differs from its verified chronology.'
    }
    if (@(Get-ChildItem -LiteralPath $reportFolder -Directory).Count -ne 0) {
        throw 'Duplicate profiler report directories remain.'
    }
    foreach ($relative in @($json.cetReport,$json.grspReport,$json.grspNativeSummary)) {
        if (!(Test-Path -LiteralPath (Join-Path $reportFolder $relative) -PathType Leaf)) {
            throw 'Combined report omitted an original profiler report.'
        }
    }
    foreach($domain in @('G-CET','G-REDscript','G-RED')){
        $ownerData=if($domain -eq 'G-CET'){$index.Cet}else{$index.Redscript}
        $folder=Join-Path $sessionCopy $domain
        if(!(Test-Path $folder)){continue}
        foreach($entry in @($ownerData.Files)){
            $p=Join-Path $folder (([string]$entry.Path).Replace('/','\'))
            if(!(Test-Path -LiteralPath $p -PathType Leaf) -or
                (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash -ne [string]$entry.Sha256){
                throw 'GCO reporting changed an indexed native owner capture.'
            }
        }
    }
    # Exercise the same end-to-end report path with two malformed timing rows.
    # This mutates only the disposable test copy and updates its synthetic index.
    $csvLines=[System.IO.File]::ReadAllLines($originalMon)
    $pmColumns=$csvLines[0].Split(',')
    $appColumn=[Array]::IndexOf($pmColumns,'Application')
    $cpuColumn=[Array]::IndexOf($pmColumns,'CPUStartQPC')
    $presentColumn=[Array]::IndexOf($pmColumns,'TimeInQPC')
    $intervalColumn=[Array]::IndexOf($pmColumns,'MsBetweenPresents')
    if (@(@($appColumn,$cpuColumn,$presentColumn,$intervalColumn) |
        Where-Object {$_ -lt 0}).Count -ne 0) {
        throw 'PresentMon test fixture is missing required timing columns.'
    }
    $gameLineIndexes=@()
    for($i=1;$i -lt $csvLines.Length;$i++) {
        if($csvLines[$i].Split(',')[$appColumn] -eq 'Cyberpunk2077.exe') {
            $gameLineIndexes+= $i
        }
    }
    if($gameLineIndexes.Count -lt 45) {
        throw 'PresentMon real fixture is too short for isolated-row recovery coverage.'
    }
    $zeroLine=$gameLineIndexes[30]
    $zeroFields=$csvLines[$zeroLine].Split(',')
    $zeroFields[$intervalColumn]='0'
    $zeroFields[$cpuColumn]=[string]([long]$zeroFields[$presentColumn]+1)
    $csvLines[$zeroLine]=$zeroFields -join ','
    $regressionLine=$gameLineIndexes[40]
    $previousFields=$csvLines[$gameLineIndexes[39]].Split(',')
    $regressionFields=$csvLines[$regressionLine].Split(',')
    $regressionFields[$cpuColumn]=[string]([long]$previousFields[$presentColumn]+1)
    $regressionFields[$presentColumn]=$previousFields[$presentColumn]
    $csvLines[$regressionLine]=$regressionFields -join ','
    [System.IO.File]::WriteAllLines($originalMon,$csvLines,[System.Text.UTF8Encoding]::new($false))
    $index.FrameTimeEvidence.Bytes=(Get-Item -LiteralPath $originalMon).Length
    $index.FrameTimeEvidence.Sha256=(Get-FileHash -LiteralPath $originalMon -Algorithm SHA256).Hash
    $index | ConvertTo-Json -Depth 70 | Set-Content -LiteralPath (
        Join-Path $sessionCopy 'collection.json') -Encoding utf8
    Remove-Item -LiteralPath $reportFolder -Recurse -Force -ErrorAction Stop
    $recoveryOutput=@(& dotnet run --configuration Release --project $project -- --stage5-profiler-report $PackageRoot $game $id 2>&1)
    if($LASTEXITCODE -ne 0) {
        $errors=@($recoveryOutput | ForEach-Object {[string]$_} |
            Where-Object {$_ -match 'Exception:|Unhandled exception|^FAIL '} |
            Select-Object -First 2)
        $message=$errors -join ' | '
        foreach($private in @($work,$PackageRoot,$game,$sessionCopy)){
            $message=$message.Replace($private,'[PATH]')
        }
        if($message.Length -gt 500){$message=$message.Substring(0,500)}
        throw ('Two-row PresentMon recovery report failed: '+$message)
    }
    $recoveredJson=Get-Content -LiteralPath (Join-Path $reportFolder 'GCO_Profiler_Report.json') -Raw |
        ConvertFrom-Json -Depth 80
    $recoveredChronology=Get-Content -LiteralPath (
        Join-Path $reportFolder 'GCO-PresentMon-Frames.v1.json') -Raw | ConvertFrom-Json -Depth 80
    $rejected=@($recoveredChronology.rejectedFrames)
    if([int]$recoveredChronology.sourceFrameCount -ne [int]$index.PresentMonAlignedFrames -or
       @($recoveredChronology.frames).Count -ne ([int]$index.PresentMonAlignedFrames - 2) -or
       $rejected.Count -ne 2 -or
       $rejected[0].sourceLine -ne ($zeroLine + 1) -or
       (($rejected[0].reasons -join ',') -ne 'ZERO_INTERVAL,PRESENT_BEFORE_CPU_START') -or
       $rejected[1].sourceLine -ne ($regressionLine + 1) -or
       (($rejected[1].reasons -join ',') -ne 'PRESENT_BEFORE_CPU_START,NON_MONOTONIC_QPC') -or
       [int]$recoveredJson.presentMonFrameCount -ne ([int]$index.PresentMonAlignedFrames - 2) -or
       [int]$recoveredJson.frameEvidence.rejectedFrameCount -ne 2 -or
       $recoveredChronology.sourceSha256 -ne (Get-FileHash -LiteralPath $originalMon -Algorithm SHA256).Hash -or
       $recoveredJson.frameEvidence.sha256 -ne $recoveredChronology.sourceSha256) {
        throw 'Combined report did not preserve and account for both rejected source rows.'
    }
    Write-Host $proof[0]
    Write-Host 'PASS combined report: two isolated PresentMon timing anomalies recorded; original test-copy evidence remains hash-accounted'
}
finally {
    if($null -ne $sessionCopy -and (Test-Path -LiteralPath $sessionCopy)){
        Remove-Item -LiteralPath $sessionCopy -Recurse -Force -ErrorAction Stop
    }
    if(Test-Path -LiteralPath $work){
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction Stop
    }
}
$global:LASTEXITCODE=0
