$ErrorActionPreference = 'Stop'
$dll='target/release/g_redscript_profiler.dll'
if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'GRSP native DLL missing' }
$bytes=[IO.File]::ReadAllBytes((Resolve-Path $dll))
if ($bytes.Length -lt 1024 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) {
  throw 'GRSP native output is not a Windows PE binary'
}
$asText=[Text.Encoding]::ASCII.GetString($bytes)
foreach($name in @('RSP_CallbackPressure.csv','RSP_CallbackTargets.csv','RSP_CallbackReuse.csv','RSP_ProxyAttribution.csv','RSP_ProxyChildren.csv','GCO-F11-Complete.flag','CP25-EXPERIMENTAL-ALLOW.txt')) {
  if (!$asText.Contains($name)) { throw "Native DLL does not embed developer writer $name" }
}
$folder='instrumentation-native-artifact'
New-Item -ItemType Directory -Force $folder | Out-Null
Copy-Item -LiteralPath $dll -Destination "$folder/G-REDscript-Profiler.dll"
Copy-Item -LiteralPath Cargo.lock -Destination "$folder/Cargo.lock"
$digest=(Get-FileHash "$folder/G-REDscript-Profiler.dll" -Algorithm SHA256).Hash.ToLowerInvariant()
"$digest  G-REDscript-Profiler.dll" | Set-Content "$folder/SHA256.txt" -Encoding ascii
$source=(git rev-parse HEAD).Trim()
if ($source.Length -ne 40) { throw 'Cannot establish source commit identity' }
@{
  schema=1
  producer='GRSP_CP25_EXPERIMENTAL_NATIVE'
  targetGame='2.5'
  targetGameFileVersion='3.0.88.46235'
  targetRED4ext='1.31.0'
  red4extRsRevision='1ea91e760c0626245449f21e184e9f860b943c48'
  sdkRevision='5246e659d783e5834cc08a90e56c8932c9ed3449'
  runtimeValidated=$false
  privateBindLayoutVerified=$false
  privateBindLayoutStaticProof=$true
  targetExecutableSha256='d36e74c47592e9c656ae250078cb40b2be63c782af5bfbeff2280d43e653fab4'
  targetAddressMapSha256='eab304f38074145ab5ef53e2aa741576ba00674138761fafff23252005948fd4'
  optInRequired=$true
  sourceCommit=$source
  sourcePath='components/grsp'
  dllSha256=$digest
  contract='outgoing invoke edges per caller, NOT callback entries'
  nativeVariant='gco_explicit_f11'
  strictF11StopOnly=$true
  build='cargo build --release --locked --features gco_explicit_f11'
} | ConvertTo-Json -Depth 4 | Set-Content "$folder/provenance.json" -Encoding utf8
Copy-Item -LiteralPath docs/CP25-NATIVE-PORT.md -Destination "$folder/CP25-NATIVE-PORT.md"
Write-Host "PASS CP2.5 candidate compile/package only; runtime unverified: $digest"
