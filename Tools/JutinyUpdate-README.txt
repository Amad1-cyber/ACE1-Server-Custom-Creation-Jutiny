Jutiny v0.05 - Build 6 - 2026-10-24

Installed features
- Enemy corpse: approximately 60 seconds, including emptied corpses. Respawn: one further minute (120 seconds after death, plus normal generator/tick/animation timing).
- 73 replacement Setup records, all 16 supplied mesh assets, supplied rock.png texture, and castle-wall enclosures around Vogus and Miutus.
- Northeast Commons: 20 native purchasable cottages across A2A4/A2A5/A3A4/A3A5. Each costs exactly 500 pyreals. No additional purchase items, no rental payments, no minimum level/allegiance. Existing one-home ownership limit remains. Account-age and 30-day purchase cooldown are disabled for Jutiny housing.
- Each cottage has native ownership/permissions, linked purchase marker, boot spot, storage and a floor decoration hook. The enclosure has 222 wall sections and one south entrance. Both maps label Northeast Commons.
- Okrog: green banderling inside the southwest cottage of Miutus, cell 7C7F0100. Talk to accept the quest before killing its enemies.
- Graveyard: landblock 7F80, east-northeast of Miutus. Thirty grave-model statics in two groups of three columns, five rows, leaving a central aisle. Thirty individually tracked zombies and one hostile human Necromancer who roams the center.
- Defeat every distinct zombie and the Necromancer, then return to Okrog. Progress is persistent and repeats at one grave do not substitute for other graves. The quest can reward a character once. A full inventory leaves the reward available for later collection.
- Sword of Obedience: base damage 15-40 (maximum 40, variance .625), speed 10, attuned 1, bonded 1. Custom Setup 0200FF10 and script 3300FF10 combine flame and white-light particle hooks plus a warm light.

Navigation (developer commands)
Northeast Commons south entrance: @teleloc A3A40001 1 18 62
Graveyard center: @teleloc 7F800024 96 90 56.1
Okrog: @teleloc 7C7F0100 39.029 41.1 50.05
Use actual coordinates from the generated JSON manifests if terrain is rebuilt.

Source and generated files
Tools/JutinyExport/Models.cs, Settlement.cs, Graveyard.cs
Tools/JutinyRules/Corpses.cs, SettlementHousing.cs, OkrogQuest.cs, MiutusLife.cs
Build/model-remaps.json; Build/jutiny_model_remaps.sql; Build/jutiny_respawn.sql
Build/jutiny_settlement.json and .sql; Build/jutiny_graveyard.json and .sql
Build/graveyard/dats and mod contain the final combined staged update.

Rebuild in order
1. dotnet build Tools/JutinyExport/JutinyExport.csproj -c Release
2. JutinyExport models <staged DAT directory> <retail base DAT directory>
3. JutinyExport settlement <staged DAT directory>
4. JutinyExport graveyard <staged DAT directory>
5. dotnet build Tools/JutinyRules/JutinyRules.csproj -c Release -o Build/graveyard/mod
6. Copy Build/jutiny_settlement.json to Build/graveyard/mod/settlement.json.
7. dotnet run --project Tools/JutinyRules.Checks/JutinyRules.Checks.csproj -c Release -p:JutinyRulesPath=C:/ACE/Build/graveyard/mod/JutinyRules.dll
8. Run verify-models, verify-settlement, verify-graveyard, verify-phase-one and verify-realm on the staged DAT directory.
9. Stop ACE and close the client. Set MYSQL_PWD for the local database account. Run Tools/Apply-Models.ps1 -Stage C:/ACE/Build/graveyard -IncludeSettlement -IncludeGraveyard.

The installer backs up server/client/export DATs, mod files, server Config.js, and ace_world/ace_shard, then applies SQL, checks installed DATs and compares file hashes. Final backup path is recorded in Build/graveyard/installed-backup.txt. Existing house ownership and character quest progress in shard Biotas are not overwritten by a repeat content import.

Rollback with ACE and the client stopped: restore server/client/export DATs, the mod directory and Config.js from the backup; import its world-and-shard.sql using the local MySQL client.

Validation
- Model geometry/material/texture references and all village wall/prop counts.
- Twenty unique house IDs, native GUID landblock encoding, all interior restrictions, 222 walls, valid storage/hook links.
- Isolated SQL imports and second imports for housing and the graveyard; exact purchase requirements, no rent entries, unique zombie profiles, sword stats and bindings.
- Mod registration against the installed ACE version; corpse countdown and quest identity/completion boundaries.
- Whole-world loading audit and existing story checks.
- Live server startup: Build 6 banner, mod v1.2, all five new content landblocks preloaded, no new-content spawn errors after moving invisible housing roots outdoors.
- Full purchase/ownership relog and complete combat quest turn-in still need in-game acceptance testing.

Version bump: version.json, ace_world.version, character server_motd, login/welcome popup messages, all five login-screen DAT artwork records, and JutinyRules startup banner are v0.05 / Build 6.
