$ErrorActionPreference = 'Stop'
$src='native-profiler-build/v2.11.0/BUILD_OUTPUT/cyber_engine_tweaks.PROFILER.asi'
$dst='cp25-native'
New-Item -ItemType Directory -Force $dst | Out-Null
Copy-Item -LiteralPath $src -Destination "$dst/cyber_engine_tweaks.PROFILER.dll"
$dll="$dst/cyber_engine_tweaks.PROFILER.dll"
$bytes=[IO.File]::ReadAllBytes((Resolve-Path $dll))
if ($bytes.Length -lt 1024 -or $bytes[0] -ne 0x4d -or $bytes[1] -ne 0x5a) { throw 'Invalid PE payload' }
$info=[Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path $dll).Path)
if ($info.ProductVersion -ne '2.16.1' -or $info.FileDescription -ne 'G-CET Native Runtime Profiler (CET 1.38.1)') { throw 'Incorrect native version' }
$text=[Text.Encoding]::Latin1.GetString($bytes)
$manifest=Get-Content MANIFEST.json -Raw | ConvertFrom-Json
foreach ($marker in $manifest.liveResultFiles) {
  if (!$text.Contains($marker)) { throw "Missing current profiler evidence writer: $marker" }
}
$hash=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  cyber_engine_tweaks.PROFILER.dll" | Set-Content "$dst/SHA256.txt" -Encoding ascii
@{
  producer='GCET_CP25_GCO_NATIVE'
  schema=1
  targetGame='2.5'
  targetCET='1.38.1'
  sourceCommit=$env:GITHUB_SHA
  sourcePath='components/cet'
  upstreamCommit='213151fa22c79182922a08a44e4a44d44739d1cd'
  productionDonor='b1fd08a55bedb9114ea9a8e11428ae1e95ec3fc3'
  officialCetSha256='f0acdad154bd0033583e0f6e675ea18b4bdb60cda28133d792a4674e6d7f228a'
  dllSha256=$hash
  runtimeValidated=$false
} | ConvertTo-Json | Set-Content "$dst/provenance.json" -Encoding utf8
