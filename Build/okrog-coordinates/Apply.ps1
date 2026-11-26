$ErrorActionPreference = 'Stop'
if (Get-Process -Name 'ACE.Server' -ErrorAction SilentlyContinue) { throw 'Stop ACE.Server through its control panel before installing the updated mod.' }
$stage = 'C:\ACE\Build\okrog-coordinates\mod'
$destination = 'C:\ACE\Mods\JutinyRules'
$backup = 'C:\ACE\Build\backup-okrog-coordinates-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
New-Item -ItemType Directory -Path $backup -Force | Out-Null
foreach ($name in @('JutinyRules.dll','JutinyRules.pdb','Meta.json')) {
    Copy-Item -LiteralPath "$destination\$name" -Destination "$backup\$name"
    Copy-Item -LiteralPath "$stage\$name" -Destination "$destination\$name" -Force
    if ((Get-FileHash -LiteralPath "$stage\$name").Hash -ne (Get-FileHash -LiteralPath "$destination\$name").Hash) { throw "Installed hash mismatch: $name" }
}
[IO.File]::WriteAllText('C:\ACE\Build\okrog-coordinates\installed-backup.txt',$backup)
Write-Host "Installed Okrog quest coordinates (0.8N, 0.0E). Backup: $backup"
