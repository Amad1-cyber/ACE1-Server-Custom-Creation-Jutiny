-- Vogus, Miju's gromnie hunt, Arakost, the quest journal and skill training. Safe to re-run.
-- Run after jutiny_db.sql and before jutiny_world.sql (which positions everything).
USE ace_world;

DROP PROCEDURE IF EXISTS jutiny_clone;
DROP PROCEDURE IF EXISTS jutiny_banderling_body;
DROP PROCEDURE IF EXISTS jutiny_set;
DROP PROCEDURE IF EXISTS jutiny_generator;
DELIMITER //
-- Copy every scalar/appearance property table of weenie src onto dst (dst's old rows removed).
CREATE PROCEDURE jutiny_clone(IN src INT, IN dst INT, IN dst_name VARCHAR(64), IN dst_type INT)
BEGIN
  REPLACE INTO weenie (class_Id, class_Name, type) VALUES (dst, dst_name, dst_type);
  DELETE FROM weenie_properties_int WHERE object_Id = dst;       INSERT INTO weenie_properties_int (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_int WHERE object_Id = src;
  DELETE FROM weenie_properties_int64 WHERE object_Id = dst;     INSERT INTO weenie_properties_int64 (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_int64 WHERE object_Id = src;
  DELETE FROM weenie_properties_bool WHERE object_Id = dst;      INSERT INTO weenie_properties_bool (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_bool WHERE object_Id = src;
  DELETE FROM weenie_properties_float WHERE object_Id = dst;     INSERT INTO weenie_properties_float (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_float WHERE object_Id = src;
  DELETE FROM weenie_properties_string WHERE object_Id = dst;    INSERT INTO weenie_properties_string (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_string WHERE object_Id = src;
  DELETE FROM weenie_properties_d_i_d WHERE object_Id = dst;     INSERT INTO weenie_properties_d_i_d (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_d_i_d WHERE object_Id = src;
  DELETE FROM weenie_properties_i_i_d WHERE object_Id = dst;     INSERT INTO weenie_properties_i_i_d (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_i_i_d WHERE object_Id = src;
  DELETE FROM weenie_properties_attribute WHERE object_Id = dst; INSERT INTO weenie_properties_attribute (object_Id, type, init_Level, level_From_C_P, c_P_Spent) SELECT dst, type, init_Level, level_From_C_P, c_P_Spent FROM weenie_properties_attribute WHERE object_Id = src;
  DELETE FROM weenie_properties_attribute_2nd WHERE object_Id = dst; INSERT INTO weenie_properties_attribute_2nd (object_Id, type, init_Level, level_From_C_P, c_P_Spent, current_Level) SELECT dst, type, init_Level, level_From_C_P, c_P_Spent, current_Level FROM weenie_properties_attribute_2nd WHERE object_Id = src;
  DELETE FROM weenie_properties_skill WHERE object_Id = dst;     INSERT INTO weenie_properties_skill (object_Id, type, level_From_P_P, s_a_c, p_p, init_Level, resistance_At_Last_Check, last_Used_Time) SELECT dst, type, level_From_P_P, s_a_c, p_p, init_Level, resistance_At_Last_Check, last_Used_Time FROM weenie_properties_skill WHERE object_Id = src;
  DELETE FROM weenie_properties_body_part WHERE object_Id = dst; INSERT INTO weenie_properties_body_part (object_Id, `key`, d_Type, d_Val, d_Var, base_Armor, armor_Vs_Slash, armor_Vs_Pierce, armor_Vs_Bludgeon, armor_Vs_Cold, armor_Vs_Fire, armor_Vs_Acid, armor_Vs_Electric, armor_Vs_Nether, b_h, h_l_f, m_l_f, l_l_f, h_r_f, m_r_f, l_r_f, h_l_b, m_l_b, l_l_b, h_r_b, m_r_b, l_r_b) SELECT dst, `key`, d_Type, d_Val, d_Var, base_Armor, armor_Vs_Slash, armor_Vs_Pierce, armor_Vs_Bludgeon, armor_Vs_Cold, armor_Vs_Fire, armor_Vs_Acid, armor_Vs_Electric, armor_Vs_Nether, b_h, h_l_f, m_l_f, l_l_f, h_r_f, m_r_f, l_r_f, h_l_b, m_l_b, l_l_b, h_r_b, m_r_b, l_r_b FROM weenie_properties_body_part WHERE object_Id = src;
  DELETE FROM weenie_properties_spell_book WHERE object_Id = dst; INSERT INTO weenie_properties_spell_book (object_Id, spell, probability) SELECT dst, spell, probability FROM weenie_properties_spell_book WHERE object_Id = src;
  DELETE FROM weenie_properties_create_list WHERE object_Id = dst; INSERT INTO weenie_properties_create_list (object_Id, destination_Type, weenie_Class_Id, stack_Size, palette, shade, try_To_Bond) SELECT dst, destination_Type, weenie_Class_Id, stack_Size, palette, shade, try_To_Bond FROM weenie_properties_create_list WHERE object_Id = src;
  DELETE FROM weenie_properties_anim_part WHERE object_Id = dst; INSERT INTO weenie_properties_anim_part (object_Id, `index`, animation_Id) SELECT dst, `index`, animation_Id FROM weenie_properties_anim_part WHERE object_Id = src;
  DELETE FROM weenie_properties_palette WHERE object_Id = dst;   INSERT INTO weenie_properties_palette (object_Id, sub_Palette_Id, offset, length) SELECT dst, sub_Palette_Id, offset, length FROM weenie_properties_palette WHERE object_Id = src;
  DELETE FROM weenie_properties_texture_map WHERE object_Id = dst; INSERT INTO weenie_properties_texture_map (object_Id, `index`, old_Id, new_Id) SELECT dst, `index`, old_Id, new_Id FROM weenie_properties_texture_map WHERE object_Id = src;
  DELETE FROM weenie_properties_generator WHERE object_Id = dst; INSERT INTO weenie_properties_generator (object_Id, probability, weenie_Class_Id, delay, init_Create, max_Create, when_Create, where_Create, stack_Size, palette_Id, shade, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z) SELECT dst, probability, weenie_Class_Id, delay, init_Create, max_Create, when_Create, where_Create, stack_Size, palette_Id, shade, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z FROM weenie_properties_generator WHERE object_Id = src;
  DELETE FROM weenie_properties_position WHERE object_Id = dst;
  DELETE a FROM weenie_properties_emote_action a JOIN weenie_properties_emote e ON e.id = a.emote_Id WHERE e.object_Id = dst;
  DELETE FROM weenie_properties_emote WHERE object_Id = dst;
END //

-- Give a cloned NPC Bogu's banderling body (setup, animations, sounds, look) and drop worn human clothing.
CREATE PROCEDURE jutiny_banderling_body(IN dst INT)
BEGIN
  DELETE FROM weenie_properties_d_i_d WHERE object_Id = dst AND type IN (1, 2, 3, 6, 7, 8, 22);
  INSERT INTO weenie_properties_d_i_d (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_d_i_d WHERE object_Id = 1669 AND type IN (1, 2, 3, 6, 7, 8, 22);
  DELETE FROM weenie_properties_anim_part WHERE object_Id = dst;   INSERT INTO weenie_properties_anim_part (object_Id, `index`, animation_Id) SELECT dst, `index`, animation_Id FROM weenie_properties_anim_part WHERE object_Id = 1669;
  DELETE FROM weenie_properties_palette WHERE object_Id = dst;     INSERT INTO weenie_properties_palette (object_Id, sub_Palette_Id, offset, length) SELECT dst, sub_Palette_Id, offset, length FROM weenie_properties_palette WHERE object_Id = 1669;
  DELETE FROM weenie_properties_texture_map WHERE object_Id = dst; INSERT INTO weenie_properties_texture_map (object_Id, `index`, old_Id, new_Id) SELECT dst, `index`, old_Id, new_Id FROM weenie_properties_texture_map WHERE object_Id = 1669;
  DELETE FROM weenie_properties_create_list WHERE object_Id = dst AND (destination_Type & 2) = 2;
  DELETE FROM weenie_properties_int WHERE object_Id = dst AND type IN (2, 113, 188);
  INSERT INTO weenie_properties_int (object_Id, type, value) SELECT dst, type, value FROM weenie_properties_int WHERE object_Id = 1669 AND type = 2;
END //

CREATE PROCEDURE jutiny_set(IN tbl VARCHAR(16), IN id INT, IN t INT, IN v VARCHAR(512))
BEGIN
  SET @sql = CONCAT('DELETE FROM weenie_properties_', tbl, ' WHERE object_Id = ', id, ' AND type = ', t);
  PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;
  SET @sql = CONCAT('INSERT INTO weenie_properties_', tbl, ' (object_Id, type, value) VALUES (', id, ', ', t, ', ', v, ')');
  PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;
END //
DELIMITER ;

-- ---------------------------------------------------------------- Vogus banderlings
CALL jutiny_clone(712, 999112, 'blacksmith_vogus_jutiny', 12);   CALL jutiny_banderling_body(999112); CALL jutiny_set('string', 999112, 1, '''Blacksmith Krag''');
CALL jutiny_clone(715, 999113, 'healer_vogus_jutiny', 12);       CALL jutiny_banderling_body(999113); CALL jutiny_set('string', 999113, 1, '''Healer Mossa''');
CALL jutiny_clone(2304, 999114, 'mage_vogus_jutiny', 12);        CALL jutiny_banderling_body(999114); CALL jutiny_set('string', 999114, 1, '''Mage Zibb''');
CALL jutiny_clone(999100, 999110, 'huntmaster_rukk_jutiny', 10); CALL jutiny_set('string', 999110, 1, '''Hunt-Master Rukk''');
CALL jutiny_clone(999100, 999111, 'portalkeeper_zarg_jutiny', 10); CALL jutiny_set('string', 999111, 1, '''Portal-Keeper Zarg''');
-- All Vogus NPCs: not attackable, talkable, normal banderling size.
CALL jutiny_set('bool', 999110, 19, '0'); CALL jutiny_set('bool', 999111, 19, '0');
CALL jutiny_set('bool', 999112, 19, '0'); CALL jutiny_set('bool', 999113, 19, '0'); CALL jutiny_set('bool', 999114, 19, '0');
CALL jutiny_set('int', 999110, 16, '32'); CALL jutiny_set('int', 999111, 16, '32');
CALL jutiny_set('float', 999110, 39, '1.1'); CALL jutiny_set('float', 999111, 39, '1.1');

-- Rukk: points newcomers to Miju and the gromnies.
INSERT INTO weenie_properties_emote (object_Id, category, probability) VALUES (999110, 7, 1); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES
  (@e, 0, 12, 0, 1, NULL),
  (@e, 1, 10, 0, 1, 'Hrrm! Welcome to Vogus, friend of Bogu. Gromnies raid our village every night!'),
  (@e, 2, 10, 2, 1, 'Miju the hunter waits at the forest edge, east along the road. Help her kill five gromnies, and she will reward you well.');

-- ---------------------------------------------------------------- Miju (female Aluvian hunter)
CALL jutiny_clone(716, 999120, 'miju_jutiny', 10);
DELETE FROM weenie_properties_create_list WHERE object_Id = 999120 AND (destination_Type & 4) = 4;   -- no shop stock
CALL jutiny_set('string', 999120, 1, '''Miju''');
CALL jutiny_set('d_i_d', 999120, 1, '0x0200004E');
CALL jutiny_set('int', 999120, 113, '2'); CALL jutiny_set('int', 999120, 188, '1');
CALL jutiny_set('int', 999120, 16, '32'); CALL jutiny_set('int', 999120, 134, '16'); CALL jutiny_set('bool', 999120, 19, '0');
INSERT INTO weenie_properties_create_list (object_Id, destination_Type, weenie_Class_Id, stack_Size, palette, shade, try_To_Bond) VALUES (999120, 2, 307, 1, 0, 0, 0);   -- carries a shortbow

-- Use: done? -> thanks. Started? -> check 5 kills. Not started -> give the hunt.
INSERT INTO weenie_properties_emote (object_Id, category, probability) VALUES (999120, 7, 1); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES (@e, 0, 12, 0, 1, NULL), (@e, 1, 21, 0, 1, 'JutinyMijuDone');
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999120, 12, 1, 'JutinyMijuDone'); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES (@e, 0, 10, 0, 1, 'Thank you again, friend. The forest is quieter since you came.');
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999120, 13, 1, 'JutinyMijuDone'); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES (@e, 0, 21, 0, 1, 'JutinyMijuStarted');
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999120, 13, 1, 'JutinyMijuStarted'); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, amount, stat) VALUES
  (@e, 0, 10, 0, 1, 'I am Miju. Gromnies nest deep in these woods and raid Vogus at night.', NULL, NULL),
  (@e, 1, 10, 2, 1, 'Hunt five of them among the trees east of here, then come back to me. I will make it worth your while.', NULL, NULL),
  (@e, 2, 22, 0, 1, 'JutinyMijuStarted', NULL, NULL),
  (@e, 3, 70, 0, 1, 'JutinyGromnieHunt', 0, NULL),     -- SetQuestCompletions: start the kill count at 0
  (@e, 4, 119, 0, 1, NULL, NULL, 1001);                -- AddContract: Gromnies of Vogus
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999120, 12, 1, 'JutinyMijuStarted'); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, min, max) VALUES (@e, 0, 30, 0, 1, 'JutinyGromnieHunt', 5, 999);   -- InqQuestSolves
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999120, 12, 1, 'JutinyGromnieHunt'); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message, amount_64, display) VALUES
  (@e, 0, 10, 0, 1, 'Five gromnies! You hunt like a true Jutinian. Here, take this - you have earned it.', NULL, NULL),
  (@e, 1, 2, 0, 1, NULL, 3000, 1),                     -- AwardXP 3,000
  (@e, 2, 22, 0, 1, 'JutinyMijuDone', NULL, NULL);
INSERT INTO weenie_properties_emote (object_Id, category, probability, quest) VALUES (999120, 13, 1, 'JutinyGromnieHunt'); SET @e = LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, message) VALUES (@e, 0, 10, 0, 1, 'Not yet - the gromnies still roam. Five of them, in the forest east of here.');

-- ---------------------------------------------------------------- creatures
CALL jutiny_clone(1611, 999400, 'gromnie_jutiny', 10);
CALL jutiny_set('string', 999400, 1, '''Gromnie''');
CALL jutiny_set('string', 999400, 45, '''JutinyGromnieHunt''');      -- KillQuest: counts toward Miju's hunt
CALL jutiny_clone(12704, 999410, 'zeophys_jutiny', 10);
CALL jutiny_set('string', 999410, 1, '''Zeophys''');
CALL jutiny_set('int', 999410, 25, '2');
DELETE FROM weenie_properties_create_list WHERE object_Id = 999410;   -- Zeophys drop nothing (no Carpenter Wasp Wing)
CALL jutiny_set('string', 999410, 45, '''JutinyZeophysKills''');      -- KillQuest: 5 kills break the Qyi Chest seal

-- Invisible spawn generators (positions/profiles for Arakost come from jutiny_world.sql).
DROP PROCEDURE IF EXISTS jutiny_generator;
DELIMITER //
CREATE PROCEDURE jutiny_generator(IN id INT, IN nm VARCHAR(64), IN max_objs INT, IN radius FLOAT)
BEGIN
  CALL jutiny_clone(0, id, nm, 1);
  INSERT INTO weenie_properties_string (object_Id, type, value) VALUES (id, 1, nm);
  INSERT INTO weenie_properties_d_i_d (object_Id, type, value) VALUES (id, 1, 0x0200026B);
  INSERT INTO weenie_properties_bool (object_Id, type, value) VALUES (id, 1, 1), (id, 11, 1), (id, 13, 1), (id, 18, 1);
  INSERT INTO weenie_properties_float (object_Id, type, value) VALUES (id, 41, 120), (id, 43, radius);
  INSERT INTO weenie_properties_int (object_Id, type, value) VALUES (id, 81, max_objs), (id, 82, max_objs);
END //
DELIMITER ;
CALL jutiny_generator(999450, 'Gromnie Forest Generator', 30, 220);
INSERT INTO weenie_properties_generator (object_Id, probability, weenie_Class_Id, delay, init_Create, max_Create, when_Create, where_Create, stack_Size, palette_Id, shade, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z)
  VALUES (999450, 1, 999400, 30, 30, 30, 4, 2, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0);   -- Scatter, 30 alive, respawn 30 s after death (permanent)
UPDATE weenie_properties_float SET value = 30 WHERE object_Id = 999450 AND type = 41;   -- check for dead gromnies every 30 s
CALL jutiny_generator(999451, 'Arakost Zeophys Generator', 10, 0);
DROP PROCEDURE jutiny_generator;

-- ---------------------------------------------------------------- Arakost loot and exit
CALL jutiny_clone(314, 999501, 'qyi_dagger_jutiny', 6);  CALL jutiny_set('string', 999501, 1, '''Qyi Dagger''');
CALL jutiny_clone(2472, 999502, 'qyi_wand_jutiny', 35);  CALL jutiny_set('string', 999502, 1, '''Qyi Wand''');
CALL jutiny_clone(307, 999503, 'qyi_bow_jutiny', 3);     CALL jutiny_set('string', 999503, 1, '''Qyi Bow''');
CALL jutiny_set('string', 999501, 16, '''A blade of blue-black Qyi steel, pried from the depths of Arakost.''');
CALL jutiny_set('string', 999502, 16, '''A wand of Qyi crystal that hums with stored light, found in Arakost.''');
CALL jutiny_set('string', 999503, 16, '''A bow of Qyi heartwood, taken from the chest at the end of Arakost.''');
CALL jutiny_clone(143, 999600, 'qyi_chest_jutiny', 20);
CALL jutiny_set('string', 999600, 1, '''Qyi Chest''');
CALL jutiny_set('string', 999600, 16, '''A chest of Qyi weapons, sealed by the Zeophys of Arakost. Defeat five of them to break the seal.''');
CALL jutiny_set('bool', 999600, 3, '0'); CALL jutiny_set('bool', 999600, 35, '0');   -- unlocked
CALL jutiny_set('float', 999600, 11, '300');                                          -- reset every 5 minutes
-- Like retail chestwedding: every profile at probability -1 and Max/InitGeneratedObjects = 3,
-- so each reset puts all three Qyi weapons in the chest (without 81/82 it generates nothing).
CALL jutiny_set('int', 999600, 81, '3'); CALL jutiny_set('int', 999600, 82, '3');
CALL jutiny_set('float', 999600, 41, '60'); CALL jutiny_set('float', 999600, 43, '1');
DELETE FROM weenie_properties_generator WHERE object_Id = 999600;
INSERT INTO weenie_properties_generator (object_Id, probability, weenie_Class_Id, delay, init_Create, max_Create, when_Create, where_Create, stack_Size, palette_Id, shade, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z) VALUES
  (999600, -1, 999501, 300, 1, 1, 2, 8, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0),
  (999600, -1, 999502, 300, 1, 1, 2, 8, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0),
  (999600, -1, 999503, 300, 1, 1, 2, 8, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0);
CALL jutiny_clone(27478, 999700, 'arakost_exit_portal_jutiny', 7);
CALL jutiny_set('string', 999700, 1, '''Portal to Vogus''');

-- ---------------------------------------------------------------- quests and journal
-- ACE's InqQuest succeeds only while a quest is still on cooldown (HasQuest && !CanSolve), so the
-- one-time story flags use a ~63-year min_Delta; the kill count (JutinyGromnieHunt) needs none.
INSERT INTO quest (name, min_Delta, max_Solves, message) VALUES
  ('JutinyEscape', 2000000000, -1, 'Freed by Bogu'), ('JutinyMijuStarted', 2000000000, -1, 'Miju''s gromnie hunt started'),
  ('JutinyGromnieHunt', 0, 5, 'Gromnies slain for Miju'), ('JutinyMijuDone', 2000000000, -1, 'Miju''s gromnie hunt complete'),
  ('JutinyArakost', 2000000000, -1, 'Entered Arakost'), ('JutinyZeophysKills', 0, 5, 'Zeophys slain in Arakost')
ON DUPLICATE KEY UPDATE min_Delta = VALUES(min_Delta), max_Solves = VALUES(max_Solves), message = VALUES(message);
-- Bogu also writes "Free from a Banderling" into the journal on first talk.
INSERT INTO weenie_properties_emote_action (emote_Id, `order`, type, delay, extent, stat)
  SELECT e.id, 7, 119, 0, 1, 1000 FROM weenie_properties_emote e WHERE e.object_Id = 999100 AND e.category = 13 AND e.quest = 'JutinyEscape';

-- ---------------------------------------------------------------- existing characters: all skills trained
UPDATE ace_shard.biota_properties_skill SET s_a_c = 2
 WHERE s_a_c = 1 AND type NOT IN (1, 2, 3, 4, 5, 9, 10, 11, 12, 13)
   AND object_Id IN (SELECT id FROM ace_shard.`character`);

-- ---------------------------------------------------------------- combat tables
-- The installed world database lacks CombatTable (DID 4) entries; values from the official ACE world release.
DELETE FROM weenie_properties_d_i_d WHERE type = 4 AND object_Id IN (999100, 999101, 999102, 999110, 999111, 999112, 999113, 999114, 999120, 999400, 999410);
INSERT INTO weenie_properties_d_i_d (object_Id, type, value) VALUES
  (999400, 4, 0x30000012), (999410, 4, 0x30000011),
  (999100, 4, 0x30000002), (999110, 4, 0x30000002), (999111, 4, 0x30000002), (999112, 4, 0x30000002), (999113, 4, 0x30000002), (999114, 4, 0x30000002),
  (999101, 4, 0x30000000), (999102, 4, 0x30000000), (999120, 4, 0x30000000);

DROP PROCEDURE jutiny_clone; DROP PROCEDURE jutiny_banderling_body; DROP PROCEDURE jutiny_set;
SELECT w.class_Id, w.type, s.value name FROM weenie w JOIN weenie_properties_string s ON s.object_Id = w.class_Id AND s.type = 1 WHERE w.class_Id BETWEEN 999100 AND 999999 ORDER BY w.class_Id;
