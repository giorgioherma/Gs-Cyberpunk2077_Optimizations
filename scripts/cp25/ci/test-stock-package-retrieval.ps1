$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('cp25-retrieval-'+[Guid]::NewGuid().ToString('N'))
try {
    $source=Join-Path $root 'source'
    $dest=Join-Path $root 'dest'
    $reports=Join-Path $root 'reports'
    [void][IO.Directory]::CreateDirectory($source)
    $original='A Mod [test]-9876-1-0.zip'
    $alias='Z repeated Mod [test].zip'
    $update='A Mod [test]-9876-2-0.zip'
    $framework='Framework-1234-1-0.zip'
    $dependency='Dependency Missing [test].zip'
    $unknown='Unknown [test].7z'
    $unmatched='Not checked.zip'
    $fixtures=@{
        $original='same bytes'; $alias='same bytes'; $update='changed bytes'
        $framework='framework'; $dependency='dependency'; $unknown='unknown'; $unmatched='unmatched'
    }
    foreach ($name in $fixtures.Keys) {
        [IO.File]::WriteAllText((Join-Path $source $name),$fixtures[$name])
    }
    $groups=@{
        $original='YES_SOURCE'; $update='MIGRATION_INCOMPATIBILITY_CANDIDATE'
        $framework='BASELINE'; $dependency='DEPENDENCY_OR_CHANGED_IMPORT'; $unknown='UNRESOLVED'
    }
    $rows=@(foreach ($name in $groups.Keys) {
        @{
            archiveSha256=(Get-FileHash -LiteralPath (Join-Path $source $name) -Algorithm SHA256).Hash.ToLowerInvariant()
            group=$groups[$name]; state=$groups[$name]
        }
    })
    $ledger=Join-Path $root 'archive-results.json'
    @{schema='gco.cp25.archive-results.v1';results=$rows} |
        ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $ledger -Encoding UTF8
    $helper=Join-Path (Split-Path $PSScriptRoot -Parent) 'Collect-CP25Packages.ps1'
    $result=& $helper -Source $source -Destination $dest -Results $ledger -ReportDirectory $reports
    if ($result.MatchedArchives -ne 6 -or $result.UniqueArchives -ne 5 -or
        $result.DuplicateArchives -ne 1 -or $result.CopiedArchives -ne 1 -or
        (Get-Content -LiteralPath (Join-Path $reports 'YES.txt') -Raw -Encoding UTF8).Trim() -cne $original -or
        (Get-Content -LiteralPath (Join-Path $reports 'NO.txt') -Raw -Encoding UTF8).Trim() -cne $update -or
        (Get-Content -LiteralPath (Join-Path $reports 'BASELINE.txt') -Raw -Encoding UTF8).Trim() -cne $framework -or
        (Get-Content -LiteralPath (Join-Path $reports 'DEPENDENCY.txt') -Raw -Encoding UTF8).Trim() -cne $dependency -or
        (Get-Content -LiteralPath (Join-Path $reports 'UNKNOWN.txt') -Raw -Encoding UTF8).Trim() -cne $unknown -or
        -not (Test-Path -LiteralPath (Join-Path $dest $original)) -or
        @(Get-ChildItem -LiteralPath $dest -File).Count -ne 1 -or
        @(Get-ChildItem -LiteralPath $source -File).Count -ne 7) {
        throw 'EXACT_FILENAME_RETRIEVAL_CONTRACT'
    }
    $csv=Import-Csv -LiteralPath (Join-Path $reports 'ALL_RESULTS.csv')
    if (@($csv).Count -ne 6 -or @($csv | Where-Object {$_.Duplicate -eq 'True'}).Count -ne 1) {
        throw 'DUPLICATE_ALIAS_REPORT_CONTRACT'
    }
    $repeat=& $helper -Source $source -Destination $dest -Results $ledger -ReportDirectory $reports
    if ($repeat.CopiedArchives -ne 0) {throw 'RETRIEVAL_REPEAT_CONTRACT'}
    [IO.File]::WriteAllText((Join-Path $dest $original),'different destination bytes')
    $refused=$false
    try { & $helper -Source $source -Destination $dest -Results $ledger -ReportDirectory $reports | Out-Null }
    catch { $refused=$_.Exception.Message -like 'Destination already contains different contents:*' }
    if (-not $refused -or [IO.File]::ReadAllText((Join-Path $dest $original)) -cne 'different destination bytes') {
        throw 'RETRIEVAL_OVERWRITE_REFUSAL_CONTRACT'
    }
    Write-Output 'Exact filename retrieval, duplicate suppression, repeat and collision refusal PASS'
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
