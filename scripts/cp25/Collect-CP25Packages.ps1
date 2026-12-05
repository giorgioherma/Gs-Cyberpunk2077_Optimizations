# Join the public, hash-only CI report to the owner's actual archive filenames.
# Never install, rename, delete, or overwrite an original package.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Source,
    [string]$Destination,
    [ValidateSet('YES','NO','DEPENDENCY','UNKNOWN','BASELINE')][string]$Group='YES',
    [string]$Results=(Join-Path $PSScriptRoot 'archive-results.json'),
    [string]$ReportDirectory=(Join-Path $PSScriptRoot 'filename-results'),
    [switch]$Recurse
)
$ErrorActionPreference='Stop'
$sourcePath=(Resolve-Path -LiteralPath $Source).Path
if (-not (Test-Path -LiteralPath $sourcePath -PathType Container)) {
    throw 'Source must be a directory.'
}
$data=Get-Content -LiteralPath $Results -Raw -Encoding UTF8 | ConvertFrom-Json
if ($data.schema -ne 'gco.cp25.archive-results.v1') {
    throw 'Unsupported compatibility report schema.'
}
$byHash=@{}
foreach ($r in @($data.results)) {
    if ($r.archiveSha256 -notmatch '^[a-f0-9]{64}$' -or $byHash.ContainsKey($r.archiveSha256)) {
        throw 'Invalid or duplicate archive identity in compatibility report.'
    }
    $classification=switch ($r.group) {
        'YES_SOURCE' {'YES'}
        'NO_SOURCE' {'NO'}
        'MIGRATION_INCOMPATIBILITY_CANDIDATE' {'NO'}
        'DEPENDENCY_OR_CHANGED_IMPORT' {'DEPENDENCY'}
        'CET_RTTI_MIGRATION_REVIEW' {'UNKNOWN'}
        'UNRESOLVED' {'UNKNOWN'}
        'BASELINE' {'BASELINE'}
        default {throw 'Unknown classification in compatibility report.'}
    }
    $byHash[$r.archiveSha256]=[pscustomobject]@{
        Group=$classification; Reason=$r.state; Detail=$r.group
    }
}
$seen=@{}
$matched=@(
    Get-ChildItem -LiteralPath $sourcePath -File -Recurse:$Recurse |
        Where-Object { $_.Extension -in '.zip','.7z','.rar' } |
        Sort-Object FullName | ForEach-Object {
            $file=$_
            $hash=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($byHash.ContainsKey($hash)) {
                $duplicate=$seen.ContainsKey($hash)
                $seen[$hash]=$true
                $record=$byHash[$hash]
                [pscustomobject]@{
                    ArchiveFilename=$file.Name
                    SourcePath=$file.FullName
                    SHA256=$hash
                    Group=$record.Group
                    Reason=$record.Reason
                    Detail=$record.Detail
                    Duplicate=$duplicate
                }
            }
        }
)
$reportPath=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportDirectory)
[void][IO.Directory]::CreateDirectory($reportPath)
$utf8=New-Object System.Text.UTF8Encoding($true)
$unique=@($matched | Where-Object {-not $_.Duplicate})
foreach ($g in 'YES','NO','DEPENDENCY','UNKNOWN','BASELINE') {
    $names=[string[]]@($unique | Where-Object {$_.Group -eq $g} | ForEach-Object {$_.ArchiveFilename})
    [IO.File]::WriteAllLines((Join-Path $reportPath ($g+'.txt')),$names,$utf8)
}
$csv=Join-Path $reportPath 'ALL_RESULTS.csv'
if ($matched.Count) {
    $matched | Export-Csv -LiteralPath $csv -NoTypeInformation -Encoding UTF8
} else {
    [IO.File]::WriteAllLines($csv,[string[]]@('ArchiveFilename,SourcePath,SHA256,Group,Reason,Detail,Duplicate'),$utf8)
}
$selected=@($unique | Where-Object {$_.Group -eq $Group})
$copied=0
if ($Destination) {
    $destPath=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
    [void][IO.Directory]::CreateDirectory($destPath)
    $targets=@{}
    $plan=@(
        foreach ($entry in $selected) {
            $target=Join-Path $destPath $entry.ArchiveFilename
            if ($targets.ContainsKey($target)) {throw "Conflicting archive filenames: $target"}
            $targets[$target]=$true
            if (Test-Path -LiteralPath $target) {
                if (-not (Test-Path -LiteralPath $target -PathType Leaf) -or
                    (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $entry.SHA256) {
                    throw "Destination already contains different contents: $target"
                }
                continue
            }
            [pscustomobject]@{Source=$entry.SourcePath; Target=$target}
        }
    )
    foreach ($item in $plan) {
        [IO.File]::Copy($item.Source,$item.Target,$false)
        $copied++
    }
}
[pscustomobject]@{
    MatchedArchives=$matched.Count
    UniqueArchives=$unique.Count
    DuplicateArchives=$matched.Count-$unique.Count
    SelectedGroup=$Group
    SelectedArchives=$selected.Count
    CopiedArchives=$copied
    ReportDirectory=$reportPath
}
