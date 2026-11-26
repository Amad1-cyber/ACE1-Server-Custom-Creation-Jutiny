param([string]$Stage = 'C:\ACE\Build\models-v2', [string]$MySqlUser = 'root', [switch]$IncludeSettlement, [switch]$IncludeGraveyard)
$ErrorActionPreference = 'Stop'
if (Get-Process ACE.Server,acclient -ErrorAction SilentlyContinue) { throw 'ACE or the client is running. Close them before installing DAT files.' }
if (-not $env:MYSQL_PWD) { throw 'Set MYSQL_PWD for the local database account.' }
$exporter = 'C:\ACE\Tools\JutinyExport\bin\Release\net8.0-windows\JutinyExport.exe'
foreach ($check in @('verify-models','verify-phase-one','verify-realm')) {
    & $exporter $check "$Stage\dats"
    if ($LASTEXITCODE -ne 0) { throw "Staged check failed: $check" }
}
if ($IncludeSettlement) {
    & $exporter verify-settlement "$Stage\dats"
    if ($LASTEXITCODE -ne 0) { throw 'Staged settlement check failed' }
}
if ($IncludeGraveyard) {
    & $exporter verify-graveyard "$Stage\dats"
    if ($LASTEXITCODE -ne 0) { throw 'Staged graveyard check failed' }
}
$backupKind = if ($IncludeGraveyard) { 'graveyard' } elseif ($IncludeSettlement) { 'settlement' } else { 'models' }
$backup = 'C:\ACE\Build\backup-' + $backupKind + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
$client = "C:\Turbine\Asheron's Call"
New-Item -ItemType Directory -Path "$backup\server","$backup\client","$backup\mod","$backup\export" -Force | Out-Null
$files = @('client_cell_1.dat','client_portal.dat')
foreach ($name in $files) {
    Copy-Item -LiteralPath "C:\ACE\Dats\$name" -Destination "$backup\server\$name"
    Copy-Item -LiteralPath "$client\$name" -Destination "$backup\client\$name"
    Copy-Item -LiteralPath "C:\ACE\Build\jutiny-export\$name" -Destination "$backup\export\$name"
}
Copy-Item -Path 'C:\ACE\Mods\JutinyRules\*' -Destination "$backup\mod"
Copy-Item -LiteralPath 'C:\ACE\Server\Config.js' -Destination "$backup\Config.js"
$mysql = 'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe'
$dump = 'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysqldump.exe'
& $dump -u $MySqlUser --single-transaction --routines --databases ace_world ace_shard "--result-file=$backup\world-and-shard.sql"
if ($LASTEXITCODE -ne 0) { throw "Database backup failed. Backup: $backup" }
$sql = (Get-Content 'C:\ACE\Build\jutiny_model_remaps.sql' -Raw) + "`nSTART TRANSACTION;`n" + (Get-Content 'C:\ACE\Build\jutiny_respawn.sql' -Raw) + "`nCOMMIT;"
if ($IncludeSettlement) { $sql += "`n" + (Get-Content 'C:\ACE\Build\jutiny_settlement.sql' -Raw) }
if ($IncludeGraveyard) { $sql += "`n" + (Get-Content 'C:\ACE\Build\jutiny_graveyard.sql' -Raw) }
[IO.File]::WriteAllText("$backup\applied.sql", $sql)
$sql | & $mysql -u $MySqlUser
if ($LASTEXITCODE -ne 0) { throw "SQL import failed. Restore backup before starting ACE: $backup" }
foreach ($name in $files) {
    foreach ($destination in @('C:\ACE\Dats',$client,'C:\ACE\Build\jutiny-export')) {
        Copy-Item -LiteralPath "$Stage\dats\$name" -Destination "$destination\$name" -Force
        if ((Get-FileHash -LiteralPath "$Stage\dats\$name").Hash -ne (Get-FileHash -LiteralPath "$destination\$name").Hash) { throw "Hash mismatch: $destination\$name" }
    }
}
Copy-Item -Path "$Stage\mod\JutinyRules.dll","$Stage\mod\JutinyRules.pdb","$Stage\mod\Meta.json" -Destination 'C:\ACE\Mods\JutinyRules' -Force
if ($IncludeSettlement) { Copy-Item -LiteralPath "$Stage\mod\settlement.json" -Destination 'C:\ACE\Mods\JutinyRules\settlement.json' -Force }
& $exporter verify-models 'C:\ACE\Dats' 
if ($LASTEXITCODE -ne 0) { throw "Installed DAT verification failed. Backup: $backup" }
if ($IncludeSettlement) {
    & $exporter verify-settlement 'C:\ACE\Dats'
    if ($LASTEXITCODE -ne 0) { throw "Installed settlement check failed. Backup: $backup" }
}
if ($IncludeGraveyard) {
    & $exporter verify-graveyard 'C:\ACE\Dats'
    if ($LASTEXITCODE -ne 0) { throw "Installed graveyard check failed. Backup: $backup" }
    Copy-Item -LiteralPath "$Stage\Config.js" -Destination 'C:\ACE\Server\Config.js' -Force
}
[IO.File]::WriteAllText("$Stage\installed-backup.txt",$backup)
Write-Host "Installed models, village walls and corpse/respawn timing. Backup: $backup"
