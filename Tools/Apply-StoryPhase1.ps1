param([string]$Stage = 'C:\ACE\Build\phase1', [string]$MySqlUser = 'root')
$ErrorActionPreference = 'Stop'
if (Get-Process ACE.Server,acclient -ErrorAction SilentlyContinue) { throw 'Stop ACE through its control panel and close the game client before deployment.' }
if (-not $env:MYSQL_PWD) { throw 'Set MYSQL_PWD for the local database account.' }
$exporter = 'C:\ACE\Tools\JutinyExport\bin\Release\net8.0-windows\JutinyExport.exe'
& $exporter verify-phase-one "$Stage\dats"
if ($LASTEXITCODE -ne 0) { throw 'Staged DAT verification failed.' }
& $exporter verify-realm "$Stage\dats"
if ($LASTEXITCODE -ne 0) { throw 'Staged realm contains missing loading records or destination cells.' }
$backup = 'C:\ACE\Build\backup-phase1-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
New-Item -ItemType Directory -Path "$backup\server","$backup\client","$backup\mod" -Force | Out-Null
$files = @('client_cell_1.dat','client_portal.dat')
$client = "C:\Turbine\Asheron's Call"
foreach ($name in $files) {
    Copy-Item -LiteralPath "C:\ACE\Dats\$name" -Destination "$backup\server\$name"
    Copy-Item -LiteralPath "$client\$name" -Destination "$backup\client\$name"
}
Copy-Item -Path 'C:\ACE\Mods\JutinyRules\*' -Destination "$backup\mod"
$mysql = 'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe'
$dump = 'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysqldump.exe'
& $dump -u $MySqlUser --single-transaction --routines --databases ace_world ace_shard "--result-file=$backup\world-and-shard.sql"
if ($LASTEXITCODE -ne 0) { throw "Database backup failed. Files retained at $backup" }
$helpers = (Get-Content 'C:\ACE\Build\jutiny_vogus.sql' -Raw).Split(@('-- ---------------------------------------------------------------- Vogus banderlings'),[StringSplitOptions]::None)[0]
$sql = $helpers + (Get-Content 'C:\ACE\Build\jutiny_phase1_content.sql' -Raw) + "`n" + (Get-Content 'C:\ACE\Build\jutiny_phase1_positions.sql' -Raw)
[IO.File]::WriteAllText('C:\ACE\Build\jutiny_phase1.sql',$sql)
$sql | & $mysql -u $MySqlUser
if ($LASTEXITCODE -ne 0) { throw "SQL import failed. Restore from $backup before starting ACE." }
foreach ($name in $files) {
    Copy-Item -LiteralPath "$Stage\dats\$name" -Destination "C:\ACE\Dats\$name" -Force
    Copy-Item -LiteralPath "$Stage\dats\$name" -Destination "$client\$name" -Force
    Copy-Item -LiteralPath "$Stage\dats\$name" -Destination "C:\ACE\Build\jutiny-export\$name" -Force
}
Copy-Item -Path "$Stage\mod\JutinyRules.dll","$Stage\mod\JutinyRules.pdb","$Stage\mod\Meta.json" -Destination 'C:\ACE\Mods\JutinyRules' -Force
& $exporter verify-phase-one 'C:\ACE\Dats'
if ($LASTEXITCODE -ne 0) { throw "Installed DAT verification failed. Restore from $backup." }
Write-Host "Story Phase 1 installed. Backup: $backup. Start ACE through the control panel."
