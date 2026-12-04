# CP2.5 target-specific inputs and metadata only. The canonical Build-Test
# script owns the common .NET runtime, UI, launcher, notices and release layout.
function Initialize-Cp25OwnerInputs([hashtable]$Pin,[string]$Work) {
  if (Test-Path -LiteralPath $Work) { throw 'CP2.5 staging requires a fresh workspace' }
  $pinFile="$Work-pins.json"
  $Pin | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $pinFile -Encoding utf8
  try {
    python scripts/cp25/stage-profiler-inputs.py --pins $pinFile --work $Work --include-engine | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'CP2.5 verified component input staging failed' }
    $proof=Get-Content -LiteralPath "$Work/verified-inputs.json" -Raw | ConvertFrom-Json
    $source=(git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $proof.stagingSourceCommit -ne $source -or
        $proof.targetGame -ne '2.5' -or
        $proof.cet.dllSha256 -ne $Pin.CetNativeDllSha256 -or
        $proof.grsp.dllSha256 -ne $Pin.GrspNativeDllSha256 -or
        $proof.engine.dllSha256 -ne $Pin.EngineNativeDllSha256) {
      throw 'CP2.5 staged input identity mismatch'
    }
    return $proof
  } finally {
    Remove-Item -LiteralPath $pinFile -Force -ErrorAction SilentlyContinue
  }
}

function Build-Cp25OwnerLauncher([string]$OwnerRoot,[string]$SourceDirectory,
    [string]$Destination,[string]$Work,[string]$Stem) {
  # Use actual owner sources/resources, not a 2.31 reference executable.
  $vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio/Installer/vswhere.exe'
  $vs=(& $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath).Trim()
  if (!$vs) { throw 'Owner launcher requires the Windows x64 compiler' }
  $vcvars=Join-Path $vs 'VC/Auxiliary/Build/vcvars64.bat'
  $source=(Resolve-Path (Join-Path $SourceDirectory 'launcher.c')).Path
  $resource=(Resolve-Path (Join-Path $SourceDirectory 'launcher.rc')).Path
  $dest=[IO.Path]::GetFullPath($Destination)
  $res=Join-Path $Work "$Stem.res"
  $obj=Join-Path $Work "$Stem.obj"
  $cmd=Join-Path $Work "$Stem.cmd"
  $lines=@(
    '@echo off'
    ('call "{0}" >nul' -f $vcvars)
    'if errorlevel 1 exit /b %errorlevel%'
    ('rc.exe /nologo /fo"{0}" "{1}"' -f $res,$resource)
    'if errorlevel 1 exit /b %errorlevel%'
    ('cl.exe /nologo /O2 /MT /DUNICODE /D_UNICODE /Fo:"{0}" "{1}" "{2}" /link /SUBSYSTEM:WINDOWS user32.lib /OUT:"{3}"' -f $obj,$source,$res,$dest)
    'exit /b %errorlevel%'
  )
  Set-Content -LiteralPath $cmd -Value $lines -Encoding ascii
  Push-Location $OwnerRoot
  try {
    & $cmd
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $dest -PathType Leaf)) {
      throw "CP2.5 owner launcher failed: $Stem"
    }
  } finally { Pop-Location }
}

# Full GCO packaging owns delivery of the independent controller payload.
# The existing pinned G-Engine generating tree is unchanged.
function Build-Cp25ControllerPayload([string]$Root,[string]$Work) {
  $build=Join-Path $Work 'controller-build'
  cmake -S components/controller -B $build -A x64 | Out-Host
  if ($LASTEXITCODE -ne 0) { throw 'G-Controller SDK configuration failed' }
  $sdk=(git -C (Join-Path $build '_deps/red4ext_sdk-src') rev-parse HEAD).Trim()
  if ($LASTEXITCODE -ne 0 -or $sdk -ne '0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e') { throw 'G-Controller SDK identity mismatch' }
  cmake --build $build --config Release --target GController gcet_controller_gate_test --parallel 2 | Out-Host
  if ($LASTEXITCODE -ne 0) { throw 'G-Controller build failed' }
  ctest --test-dir $build -C Release -R '^native_controller_gate$' --output-on-failure | Out-Host
  if ($LASTEXITCODE -ne 0) { throw 'G-Controller gesture contract failed' }
  $dll=Join-Path $build 'Release/G-Controller.dll'
  if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'G-Controller DLL missing' }
  $bytes=[IO.File]::ReadAllBytes($dll)
  if ($bytes.Length -lt 1024 -or $bytes[0] -ne 0x4d -or $bytes[1] -ne 0x5a) { throw 'G-Controller invalid PE' }
  $prefix='components/cet-resolver/app/runtime/native'
  $dllPath="$prefix/G-Controller.dll"
  $iniPath="$prefix/G-Controller.ini"
  $directory=Join-Path $Root $prefix
  New-Item -ItemType Directory -Force $directory | Out-Null
  if ((Test-Path -LiteralPath (Join-Path $Root $dllPath)) -or
      (Test-Path -LiteralPath (Join-Path $Root $iniPath)) -or
      (Test-Path -LiteralPath (Join-Path $Root 'G-Controller.zip'))) { throw 'Duplicate controller payload' }
  Copy-Item -LiteralPath $dll -Destination (Join-Path $Root $dllPath)
  @('[Controller]','StartEnabled=0') | Set-Content -LiteralPath (Join-Path $Root $iniPath) -Encoding ascii
  $source=(git rev-parse HEAD).Trim()
  if ($LASTEXITCODE -ne 0 -or $source -ne $env:GITHUB_SHA) { throw 'G-Controller source identity changed' }
  $digest=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant()
  Write-Host "PASS G-Controller bundled DLL SHA256=$digest; gameplay validation pending"
  return @{
    dllPath=$dllPath; iniPath=$iniPath
    dllSha256=$digest; iniSha256=(Get-FileHash -LiteralPath (Join-Path $Root $iniPath) -Algorithm SHA256).Hash.ToLowerInvariant()
    sourceCommit=$source; ciRun=[long]$env:GITHUB_RUN_ID
    sdkCommit=$sdk; runtimeValidated=$false
  }
}

function Write-Cp25ComponentManifest([string]$Root,[hashtable]$Pin,$Proof,
    [string]$NativeAdmission,[string]$NativeSha256,$Controller=$null) {
  function Hash([string]$File) { (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash.ToLowerInvariant() }
  $source=(git rev-parse HEAD).Trim()
  if ($LASTEXITCODE -ne 0 -or $source -ne $Proof.stagingSourceCommit) { throw 'Package source changed after input staging' }
  $components=Join-Path $Root 'components'
  $cetPath='components/cet/G-CET-Runtime-Profiler.exe'
  $grspPath='components/grsp/G-REDscript-Profiler.exe'
  $entries=@(
    @{ id='cet'; executable=$cetPath; sha256=(Hash (Join-Path $Root $cetPath)); sourceCommit=$source;
       nativeSourceCommit=$Proof.cet.source; nativeSha256=$Proof.cet.dllSha256;
       ciRun=$Proof.cet.run; artifactId=$Proof.cet.artifact },
    @{ id='grsp'; executable=$grspPath; sha256=(Hash (Join-Path $Root $grspPath)); sourceCommit=$source;
       nativeSourceCommit=$Proof.grsp.source; nativeSha256=$Proof.grsp.dllSha256;
       ciRun=$Proof.grsp.run; artifactId=$Proof.grsp.artifact }
  )
  $payloadPaths=@(
    'components/cet/payload/cyber_engine_tweaks.PROFILER.dll',
    'components/cet/payload/0-Engine/modules/G-CET/Scheduler.lua',
    'components/cet/payload/CETProfilerControls/init.lua',
    'components/grsp/payload/G-REDscript-Profiler.dll',
    'components/presentmon/PresentMon.exe',
    'components/cet/MANIFEST.json',
    'components/grsp/MANIFEST.json'
  )
  VerifyFile (Join-Path $Root $payloadPaths[0]) $Pin.CetNativeDllSha256
  VerifyFile (Join-Path $Root $payloadPaths[1]) $Proof.schedulerSha256
  VerifyFile (Join-Path $Root $payloadPaths[3]) $Pin.GrspNativeDllSha256
  VerifyFile (Join-Path $Root $payloadPaths[4]) 'b2a706bc6ad475749e3b7e3409263aa1e6906d45bdcf993f6dbc0f660188f1af'
  $payloads=@($payloadPaths | ForEach-Object { @{ path=$_; sha256=(Hash (Join-Path $Root $_)) } })
  $resolverRelative='components/cet-resolver/app'
  $resolver=Join-Path $Root $resolverRelative
  $native=Join-Path $resolver 'runtime/native'
  $nativeFiles=@(Get-ChildItem -LiteralPath $native -File -Filter '*.dll' -Recurse -ErrorAction SilentlyContinue)
  if ($null -ne $Controller) {
    if ($Controller.dllPath -ne "$resolverRelative/runtime/native/G-Controller.dll" -or
        $Controller.iniPath -ne "$resolverRelative/runtime/native/G-Controller.ini") { throw 'Invalid controller component paths' }
    VerifyFile (Join-Path $Root $Controller.dllPath) $Controller.dllSha256
    VerifyFile (Join-Path $Root $Controller.iniPath) $Controller.iniSha256
    $controllerFull=[IO.Path]::GetFullPath((Join-Path $Root $Controller.dllPath))
    if (@($nativeFiles | Where-Object { $_.FullName -eq $controllerFull }).Count -ne 1) { throw 'Controller native inventory missing' }
    $nativeFiles=@($nativeFiles | Where-Object { $_.FullName -ne $controllerFull })
  }
  if ($NativeAdmission -eq 'admitted') {
    if ($Proof.engine.runtimeValidated -ne $false -or $Proof.engine.privateDispatchAdmitted -ne $false -or
        $Pin.EngineDispatchAdmission -ne 'refused' -or
        [string]::IsNullOrWhiteSpace($Pin.EngineDispatchEvidence) -or
        [string]::IsNullOrWhiteSpace($Pin.EngineAdmissionEvidence)) {
      throw 'CP2.5 native development admission or closed dispatch evidence invalid'
    }
    if ($nativeFiles.Count -ne 1 -or $nativeFiles[0].Name -ne 'G-Engine.dll' -or
        !$NativeSha256 -or $NativeSha256 -ne $Proof.engine.dllSha256) { throw 'Admitted CP2.5 native service identity missing' }
    VerifyFile $nativeFiles[0].FullName $NativeSha256
  } elseif ($nativeFiles.Count -ne 0) {
    throw 'Unadmitted native service must not be copied into the package'
  }
  $resolverEntry=@{
    id='cet-resolver'; executable="$resolverRelative/G-CET-Resolver.exe"
    sha256=(Hash (Join-Path $resolver 'G-CET-Resolver.exe'))
    sourceCommit=$source; framework='net10.0-windows'
    nativeTargetGame='2.5'; nativeAdmission=$NativeAdmission
    nativeAdmissionEvidence=$Pin.EngineAdmissionEvidence
    nativeRuntimeValidated=$false
    privateDispatchAdmission=$Pin.EngineDispatchAdmission
    privateDispatchEvidence=$Pin.EngineDispatchEvidence
    nativeSha256=if($NativeAdmission -eq 'admitted'){$NativeSha256}else{$null}
    files=@(Get-ChildItem -LiteralPath $resolver -File -Recurse | Sort-Object FullName | ForEach-Object {
      @{ path=[IO.Path]::GetRelativePath($Root,$_.FullName).Replace('\','/'); sha256=(Hash $_.FullName) }
    })
  }
  if ($NativeAdmission -eq 'admitted') {
    $resolverEntry.nativeSourceCommit=$Proof.engine.source
    $resolverEntry.nativeOwnerCiRun=$Proof.engine.run
    $resolverEntry.nativeOwnerArtifactId=$Proof.engine.artifact
    $resolverEntry.nativeDeploymentPath='red4ext/plugins/G-NativeRuntime/G-Engine.dll'
    $resolverEntry.nativeManifestPath='red4ext/plugins/G-NativeRuntime/G-Native.locations'
  }
  $manifest=@{
    schemaVersion=3; targetGame='2.5'
    frameworks=@{
      gameFileVersion=$Pin.GameFileVersion; gameExecutableSha256=$Pin.GameExecutableSha256
      cetVersion=$Pin.CetVersion; cetOfficialSha256=$Pin.CetOfficialSha256
      red4extVersion=$Pin.Red4extVersion; redscriptVersion=$Pin.RedscriptVersion
      sccExeSha256=$Pin.SccExeSha256; sccLibrarySha256=$Pin.SccLibrarySha256
      addressMapSha256=$Pin.AddressMapSha256
    }
    components=$entries; payloads=$payloads; analysisTools=@($resolverEntry)
  }
  if ($null -ne $Controller) { $manifest.controllerPayload=$Controller }
  $manifest | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $components 'manifest.json') -Encoding utf8
  @{
    targetGame='2.5'; sourceCommit=$source; verifiedInputs=$Proof
    controllerPayload=$Controller
    engineAdmission=$NativeAdmission; engineAdmissionEvidence=$Pin.EngineAdmissionEvidence
    engineRuntimeValidated=$false
    privateDispatchAdmission=$Pin.EngineDispatchAdmission; privateDispatchEvidence=$Pin.EngineDispatchEvidence
  } | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $components 'COMPONENT-PROVENANCE.json') -Encoding utf8
}
