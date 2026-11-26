param([string]$NewVersion = '', [switch]$IncrementBuild = $true)
$ErrorActionPreference = 'Stop'
$versionFile = 'C:\ACE\version.json'
$info = Get-Content -LiteralPath $versionFile -Raw | ConvertFrom-Json
if ($NewVersion) {
    if ($NewVersion -notmatch '^v?\d+(\.\d+){1,3}$') { throw 'Version must be numeric, such as v0.05.' }
    $info.Version = if ($NewVersion.StartsWith('v')) { $NewVersion } else { 'v' + $NewVersion }
}
if ($IncrementBuild) { $info.Build = [int]$info.Build + 1 }
$info.DatabaseVersion = $info.Version.TrimStart('v') + '.' + $info.Build
$info.LastDeployed = (Get-Date).ToUniversalTime().ToString('o')
$label = "$($info.ServerName) $($info.Version) [Build $($info.Build)]"
$motd = @"
Welcome to $label!

Northeast Commons: 20 cottages, 500 pyreals each. No rent or extra purchase items. Find the walled settlement in northeast Jutiny.

Okrog's Graveyard: speak to green Okrog inside Miutus's southwest cottage. Defeat all 30 graveyard zombies and the human Necromancer, then return for the Sword of Obedience: 15-40 damage, speed 10, attuned and bonded, with light and flame particles.

New object models and castle walls around Vogus and Miutus. Enemy corpses last one minute, followed by a further minute before respawn.
"@
function SqlLiteral([string]$Value) { return "'" + $Value.Replace('\','\\').Replace("'","''") + "'" }
$labelSql = SqlLiteral $label
$motdSql = SqlLiteral $motd
$welcomeSql = SqlLiteral "Welcome to $label! Speak to Bogu atop the starting tower to begin your escape. Explore Vogus and Miutus, and visit green Okrog inside Miutus's southwest cottage for his graveyard quest."
$versionSql = SqlLiteral $info.Version.TrimStart('v')
$sql = @"
START TRANSACTION;
INSERT INTO ace_shard.config_properties_string(``key``,value,description) VALUES
('server_motd',$motdSql,'Jutiny character login message'),
('popup_header',$labelSql,'Jutiny welcome header'),
('popup_motd',$motdSql,'Jutiny login welcome and release notes'),
('popup_welcome',$welcomeSql,'Jutiny new-character welcome')
ON DUPLICATE KEY UPDATE value=VALUES(value);
UPDATE ace_world.version SET base_Version=$versionSql,patch_Version='$($info.Build)',last_Modified=NOW() WHERE id=1;
COMMIT;
"@
$settings = Get-Content -LiteralPath 'C:\ACE\Server\Config.js' -Raw | ConvertFrom-Json
$db = $settings.MySql.World
$previousPassword = $env:MYSQL_PWD
try {
    if (-not $env:MYSQL_PWD) { $env:MYSQL_PWD = $db.Password }
    $sql | & 'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe' -u $db.Username -h $db.Host
    if ($LASTEXITCODE -ne 0) { throw 'Version/login-message SQL update failed; version.json was not changed.' }
} finally { $env:MYSQL_PWD = $previousPassword }
$info | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $versionFile -Encoding UTF8
[IO.File]::WriteAllText('C:\ACE\Build\jutiny_release.sql',$sql)
Write-Host "Updated $label and character login welcome messages."
