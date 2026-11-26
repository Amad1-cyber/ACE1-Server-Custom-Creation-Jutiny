Jutiny - Story Phase 1

Caps: level 40, each primary attribute 200, each skill 250. The server caps
combat values including buffs. Existing over-cap characters are normalized on
login; removed attribute/skill investment XP is returned to available XP.
Health/stamina/mana investment tables are separate and were not changed.

Alignment starts neutral (0), persists in player property-int 10000, and is
clamped to -5000..+5000. Right-click / examine yourself to see the score and a
20-segment text meter inside the native examine panel. This is not a separate
colored HUD widget. Rewards: Bogu's escape +100, Miju's hunt +150, Mintu +250.
Existing completed quests are not retroactively awarded alignment.

Mintu stands in Vogus at local 88,104. Talk to accept the Bogu Drudge hunt.
Kill ten level-10 black Bogu Drudges at the stone-arch ruins northeast of Vogus
(landblock 0x7B7D), then return to Mintu for 10,000 XP and +250 alignment.
Mintu directs you farther northeast to Miutus (0x7C7F), with ten houses,
ten friendly black banderling villagers, and one usable healing pool in its
square. Drudges respawn after 120 seconds. The hunt pays once per character.

Source and rebuild:
  Tools/JutinyRules: server Harmony rules and alignment/examine changes.
  Tools/JutinyExport/PhaseOne.cs: additive DAT patch and placement SQL.
  Build/jutiny_phase1_content.sql: NPCs, monsters, pool and quest dialogue.
  Build/jutiny_phase1_positions.sql: generated placements and ten spawn slots.
  JutinyExport phase-one <datDirectory> applies to already-finalized DATs.
  JutinyExport finalize also applies Phase 1 to future complete exports.
  Run phase-one again when sites move, then import the new placement SQL.

Checks:
  dotnet build Tools/JutinyRules/JutinyRules.csproj -c Release -o Build/phase1/mod
  dotnet run --project Tools/JutinyRules.Checks/JutinyRules.Checks.csproj -c Release
  JutinyExport verify-phase-one <datDirectory>
  Set MYSQL_PWD locally, then python Tools/Check-PhaseOneSql.py
  SQL checks use the separate jutiny_phase1_check database.

Deployment:
  Close the game and save/stop ACE using its control panel.
  Set MYSQL_PWD locally and run Tools/Apply-StoryPhase1.ps1.
  It backs up both installed DATs, the mod, ace_world and ace_shard before
  applying the SQL, mod and DATs. Start ACE again using its control panel.
  Rollback with ACE stopped: restore backed-up server/client DATs and mod,
  then import world-and-shard.sql from the same backup directory.

In-game acceptance checks still needed: examine-panel layout/text wrapping,
black creature appearance, ruin scenery and house entrances, a full ten-kill
turn-in, healing-pool use, and capped spending/buffs on a logged-in player.

Realm-loading repair (2026-10-24):
  The ruins terrain advertised HasObjects without its 0x7B7DFFFE info record.
  The client requested that record during login and stayed in portal space.
  The ruins exporter now writes it, and verify-phase-one asserts it exists.
  JutinyExport repair-realm <datDirectory> repairs missing info records for
  every terrain block advertising objects; verify-realm checks without writing.
  It also verifies interior cells/geometry at all five Jutiny destinations.
  Full audit: 5,350 flagged blocks, one missing info repaired, zero remaining.
  Server DAT patching is enabled to deliver requested landblock data, and
  the ruins, Miutus and forest surroundings now preload at startup.
  Miutus is labeled on both maps; JutinyExport maps <datDirectory> refreshes
  map textures without rebuilding the island or changing quest/character data.
