-- Jutiny fresh world + Bogu's escape story. Safe to re-run.
USE ace_world;

-- 1. Fresh world: back up and remove every retail spawn (NPCs, monsters, portals, doors, lifestones).
CREATE TABLE IF NOT EXISTS landblock_instance_dereth_backup LIKE landblock_instance;
CREATE TABLE IF NOT EXISTS landblock_instance_link_dereth_backup LIKE landblock_instance_link;
CREATE TABLE IF NOT EXISTS encounter_dereth_backup LIKE encounter;
INSERT IGNORE INTO landblock_instance_dereth_backup (guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child, last_Modified)
  SELECT guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child, last_Modified
  FROM landblock_instance WHERE guid NOT BETWEEN 999900 AND 999999;
INSERT IGNORE INTO landblock_instance_link_dereth_backup SELECT * FROM landblock_instance_link;
INSERT IGNORE INTO encounter_dereth_backup SELECT * FROM encounter;
DELETE FROM landblock_instance_link;
DELETE FROM landblock_instance WHERE guid NOT BETWEEN 999900 AND 999999;
DELETE FROM encounter;

-- 2. Bogu, the banderling chieftain who freed you.
DELETE FROM weenie_properties_string WHERE object_Id = 999100 AND type = 1;
INSERT INTO weenie_properties_string (object_Id, type, value) VALUES (999100, 1, 'Bogu');
-- ItemUseable = Remote (32) so players can click / talk to the NPCs.
DELETE FROM weenie_properties_int WHERE object_Id IN (999100, 999101, 999102) AND type = 16;
INSERT INTO weenie_properties_int (object_Id, type, value) VALUES (999100, 16, 32), (999101, 16, 32), (999102, 16, 32);

DELETE a FROM weenie_properties_emote_action a JOIN weenie_properties_emote e ON e.id = a.emote_Id WHERE e.object_Id IN (999100, 999101, 999102);
DELETE FROM weenie_properties_emote WHERE object_Id IN (999100, 999101, 999102);

-- Use -> check the escape quest.
INSERT INTO weenie_properties_emote (object_Id, category, probability) VALUES (999100, 7, 1);
SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES
  (@e, 0, 12, 0, 1, NULL),                    -- TurnToTarget
  (@e, 1, 21, 0, 1, 'JutinyEscape');          -- InqQuest

-- First talk: Bogu tells you he freed you, rewards you, and stamps the escape.
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999100, 13, 1, 'JutinyEscape');
SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, amount_64, display) VALUES
  (@e, 0, 10, 0, 1, 'Hrrrm! You awake at last, little one. I am Bogu, chieftain of the banderlings.', NULL, NULL),
  (@e, 1, 10, 2, 1, 'Bogu and his warband smashed the tower keepers and broke your shackles. Bogu freed you!', NULL, NULL),
  (@e, 2, 10, 2, 1, 'The keepers are gone. Go now - get your life back together. You are free once more!', NULL, NULL),
  (@e, 3, 2, 0, 1, NULL, 1000, 1),            -- AwardXP
  (@e, 4, 22, 0, 1, 'JutinyEscape', NULL, NULL),  -- StampQuest
  (@e, 5, 10, 1, 1, 'Freedom afoot! Jutiny is yours to roam.', NULL, NULL);
-- Then a starting weapon for the chosen profession (checked via its trained skill).
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, stat) VALUES
  (@e, 6, 45, 1, 1, 'JutinyRoleMage', 34);    -- InqSkillTrained: War Magic

-- War Mage -> wand.
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999100, 22, 1, 'JutinyRoleMage');
SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, weenie_Class_Id, stack_Size) VALUES
  (@e, 0, 10, 0, 1, 'Bogu smell magic on you. Take this wand - burn the beasts of Jutiny!', NULL, NULL),
  (@e, 1, 3, 0, 1, NULL, 2472, 1);            -- Give: Wand

-- Not a mage -> check Missile Weapons.
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999100, 23, 1, 'JutinyRoleMage');
SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, stat) VALUES
  (@e, 0, 45, 0, 1, 'JutinyRoleBow', 47);     -- InqSkillTrained: Missile Weapons

-- Bow Hunter -> shortbow + arrows.
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999100, 22, 1, 'JutinyRoleBow');
SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, weenie_Class_Id, stack_Size) VALUES
  (@e, 0, 10, 0, 1, 'You have hunter eyes. Take this bow and arrows - hunt well!', NULL, NULL),
  (@e, 1, 3, 0, 1, NULL, 307, 1),             -- Give: Shortbow
  (@e, 2, 3, 0, 1, NULL, 300, 50);            -- Give: 50 Arrows

-- Soldier -> dagger.
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999100, 23, 1, 'JutinyRoleBow');
SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, weenie_Class_Id, stack_Size) VALUES
  (@e, 0, 10, 0, 1, 'A fighter! Take this dagger, Bogu took it from the tower keepers.', NULL, NULL),
  (@e, 1, 3, 0, 1, NULL, 314, 1);             -- Give: Dagger

-- Later talks.
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999100, 12, 1, 'JutinyEscape');
SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES
  (@e, 0, 12, 0, 1, NULL),
  (@e, 1, 10, 0, 1, 'You are free, friend. Bogu''s work is done - go, Jutiny waits for you!');

-- 3. Freed prisoners: "We're free!" (one line picked at random per click).
DROP PROCEDURE IF EXISTS jutiny_prisoner_lines;
DELIMITER //
CREATE PROCEDURE jutiny_prisoner_lines(IN wcid INT)
BEGIN
  INSERT INTO weenie_properties_emote (object_Id, category, probability) VALUES (wcid, 7, 0.34);
  SET @e = LAST_INSERT_ID();
  INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES
    (@e, 0, 12, 0, 1, NULL), (@e, 1, 10, 0, 1, 'We''re free! Bogu broke our chains!');
  INSERT INTO weenie_properties_emote (object_Id, category, probability) VALUES (wcid, 7, 0.67);
  SET @e = LAST_INSERT_ID();
  INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES
    (@e, 0, 12, 0, 1, NULL), (@e, 1, 10, 0, 1, 'We''re free! I never thought I would see the sky again.');
  INSERT INTO weenie_properties_emote (object_Id, category, probability) VALUES (wcid, 7, 1);
  SET @e = LAST_INSERT_ID();
  INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES
    (@e, 0, 12, 0, 1, NULL), (@e, 1, 10, 0, 1, 'We''re free! Go on - speak with Bogu, he freed us all.');
END //
DELIMITER ;
CALL jutiny_prisoner_lines(999101);
CALL jutiny_prisoner_lines(999102);
DROP PROCEDURE jutiny_prisoner_lines;

SELECT (SELECT COUNT(*) FROM landblock_instance) instances_left,
       (SELECT COUNT(*) FROM landblock_instance_dereth_backup) instances_backed_up,
       (SELECT COUNT(*) FROM encounter) encounters_left,
       (SELECT COUNT(*) FROM weenie_properties_emote WHERE object_Id IN (999100, 999101, 999102)) jutiny_emotes;
