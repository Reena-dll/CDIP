param(
    [switch]$Apply
)

$ErrorActionPreference = "Stop"

$storagePath = Join-Path $PSScriptRoot "../.storage"

if (-not (Test-Path -LiteralPath $storagePath)) {
    Write-Host "Storage directory not found."
    return
}

$storageKeys = @(
    docker exec cdip-postgres psql `
        -U cdip_user `
        -d cdip_db `
        -At `
        -v ON_ERROR_STOP=1 `
        -c "SELECT storage_key FROM public.import_jobs;"
)

if ($LASTEXITCODE -ne 0) {
    throw "Database query failed. Cleanup aborted."
}

$cutoff = [DateTime]::UtcNow.AddHours(-24)

$orphans = @(
    Get-ChildItem -LiteralPath $storagePath -File |
        Where-Object {
            $_.Name -match '^[a-fA-F0-9]{32}(\.csv|\.tmp|\.csv\.tmp)$' -and
            $_.LastWriteTimeUtc -lt $cutoff -and
            $_.Name -notin $storageKeys
        }
)

$orphans | Select-Object Name, Length, LastWriteTimeUtc

Write-Host "Orphan files found: $($orphans.Count)"

if ($Apply -and $orphans.Count -gt 0) {

    $confirmation = Read-Host `
        "Have you stopped all API and Worker instances? Type YES"

    if ($confirmation -cne "YES") {
        Write-Host "Cleanup cancelled."
        return
    }

    foreach ($file in $orphans) {
        Remove-Item -LiteralPath $file.FullName
        Write-Host "Deleted: $($file.Name)"
    }
}
else {
    Write-Host "Dry run. No files deleted."
}