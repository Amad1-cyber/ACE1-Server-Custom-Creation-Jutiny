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

-- Bunk chests in the homes of Vogus and Miutus (picking one is theft), lockpicks at Krag's
-- smithy, and Oke's Blue Wasp hunt in Miutus. Run with the established Jutiny clone/set
-- procedures (see jutiny_vogus.sql), after jutiny_miutus_content.sql. Safe to re-run.
USE ace_world;

-- ---------------------------------------------------------------- bunk chests
-- Locked villager chest; relocks and refills every 10 minutes. JutinyRules lowers the
-- alignment of anyone who picks the lock (thievery).
CALL jutiny_clone(1251,999610,'bunk_chest_jutiny',20);
CALL jutiny_set('string',999610,1,'''Bunk Chest''');
CALL jutiny_set('string',999610,12,'''jutinybunk''');
CALL jutiny_set('string',999610,16,'''A bunk chest belonging to a villager, locked tight. Picking its lock is stealing, and thieves lose alignment.''');
CALL jutiny_set('bool',999610,3,'1'); CALL jutiny_set('bool',999610,35,'1');
CALL jutiny_set('int',999610,38,'20');                          -- ResistLockpick: a fair challenge for a new picker
CALL jutiny_set('float',999610,11,'600');                       -- ResetInterval: relock and refill after 10 minutes
CALL jutiny_set('int',999610,81,'1'); CALL jutiny_set('int',999610,82,'1');
CALL jutiny_set('float',999610,41,'60'); CALL jutiny_set('float',999610,43,'1');
DELETE FROM weenie_properties_generator WHERE object_Id=999610;
INSERT INTO weenie_properties_generator (object_Id,probability,weenie_Class_Id,delay,init_Create,max_Create,when_Create,where_Create,stack_Size,palette_Id,shade,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z)
  VALUES (999610,-1,273,600,1,1,2,8,40,0,0,0,0,0,0,1,0,0,0);   -- a villager's savings: 40 pyreals

-- Blacksmith Krag sells lockpicks.
DELETE FROM weenie_properties_create_list WHERE object_Id=999112 AND destination_Type=4 AND weenie_Class_Id IN (511,513);
INSERT INTO weenie_properties_create_list (object_Id,destination_Type,weenie_Class_Id,stack_Size,palette,shade,try_To_Bond)
  VALUES (999112,4,511,-1,0,0,0), (999112,4,513,-1,0,0,0);     -- Crude and Plain Lockpicks

-- ---------------------------------------------------------------- Oke and the Blue Wasps
-- Oke is one of the black banderling villagers of Miutus (he takes villager slot 999956).
CALL jutiny_clone(999131,999133,'oke_miutus_jutiny',10);
CALL jutiny_set('string',999133,1,'''Oke''');
CALL jutiny_set('string',999133,16,'''Oke, a black banderling of Miutus, worries about the Blue Wasp nest north of the village.''');
CALL jutiny_set('bool',999133,19,'0'); CALL jutiny_set('int',999133,16,'32'); CALL jutiny_set('int',999133,67,'1');

CALL jutiny_clone(215,999440,'blue_wasp_jutiny',10);
CALL jutiny_set('string',999440,1,'''Blue Wasp''');
CALL jutiny_set('string',999440,20,'''Blue Wasps''');
CALL jutiny_set('string',999440,45,'''JutinyOkeWasps''');         -- KillQuest: Oke's count of three
DELETE FROM weenie_properties_create_list WHERE object_Id=999440;

-- Three wasps in one nest (profiles come from jutiny_oke_positions.sql), back 2 minutes after death.
CALL jutiny_clone(999451,999457,'blue_wasp_nest_generator_jutiny',1);
CALL jutiny_set('string',999457,1,'''Blue Wasp Nest Generator''');
CALL jutiny_set('int',999457,81,'3'); CALL jutiny_set('int',999457,82,'3'); CALL jutiny_set('float',999457,41,'30');

-- Appears where the third wasp falls; JutinyRules hands its treasure to the hunter who earned it.
CALL jutiny_clone(143,999620,'big_treasure_chest_jutiny',20);
CALL jutiny_set('string',999620,1,'''Big Treasure Chest''');
CALL jutiny_set('string',999620,16,'''The hoard of the Blue Wasps: 4,000 pyreals and the Shield of Honko.''');
CALL jutiny_set('bool',999620,3,'0'); CALL jutiny_set('bool',999620,35,'0');
CALL jutiny_set('float',999620,39,'1.6');
DELETE FROM weenie_properties_generator WHERE object_Id=999620;
DELETE FROM weenie_properties_int WHERE object_Id=999620 AND type IN (81,82);
DELETE FROM weenie_properties_float WHERE object_Id=999620 AND type IN (11,41);

CALL jutiny_clone(91,999630,'shield_of_honko_jutiny',2);
CALL jutiny_set('string',999630,1,'''Shield of Honko''');
CALL jutiny_set('string',999630,16,'''The Shield of Honko, guarded by the Blue Wasps of Miutus. Armor Level 150. Attuned and non-droppable; retained on death.''');
CALL jutiny_set('int',999630,28,'150'); CALL jutiny_set('int',999630,33,'1'); CALL jutiny_set('int',999630,114,'1');

INSERT INTO quest (name,min_Delta,max_Solves,message) VALUES
  ('JutinyOkeStarted',2000000000,1,'Oke asked you to clear the Blue Wasp nest'),
  ('JutinyOkeWasps',0,3,'Blue Wasps slain for Oke'),
  ('JutinyOkeDone',2000000000,1,'Claimed the Blue Wasps'' treasure')
ON DUPLICATE KEY UPDATE min_Delta=VALUES(min_Delta),max_Solves=VALUES(max_Solves),message=VALUES(message);

DROP PROCEDURE jutiny_clone; DROP PROCEDURE jutiny_banderling_body; DROP PROCEDURE jutiny_set;

USE ace_world;
DELETE FROM landblock_instance WHERE guid BETWEEN 999979 AND 999990;
INSERT INTO landblock_instance (guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child) VALUES
(999979, 999610, 2038104340, 64.029, 64.1, 60.05, 1, 0, 0, 0, 0),
(999980, 999610, 2038104346, 97.482, 153.759, 62.05, 1, 0, 0, 0, 0),
(999981, 999610, 2088698112, 40.029, 40.1, 50.05, 1, 0, 0, 0, 0),
(999982, 999610, 2088698117, 76.029, 40.1, 50.05, 1, 0, 0, 0, 0),
(999983, 999610, 2088698122, 112.029, 40.1, 50.05, 1, 0, 0, 0, 0),
(999984, 999610, 2088698127, 148.029, 40.1, 50.05, 1, 0, 0, 0, 0),
(999985, 999610, 2088698132, 40.029, 96.1, 50.05, 1, 0, 0, 0, 0),
(999986, 999610, 2088698137, 148.029, 96.1, 50.05, 1, 0, 0, 0, 0),
(999987, 999610, 2088698142, 40.029, 152.1, 50.05, 1, 0, 0, 0, 0),
(999988, 999610, 2088698147, 76.029, 152.1, 50.05, 1, 0, 0, 0, 0),
(999989, 999610, 2088698152, 112.029, 152.1, 50.05, 1, 0, 0, 0, 0),
(999990, 999610, 2088698157, 148.029, 152.1, 50.05, 1, 0, 0, 0, 0);

USE ace_world;
DELETE FROM landblock_instance WHERE guid IN (999956, 999991, 999992);
INSERT INTO landblock_instance (guid, weenie_Class_Id, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z, is_Link_Child) VALUES
(999991, 999133, 2088697869, 40, 108, 50.1, 1, 0, 0, 0, 0),
(999992, 999457, 2088763430, 96, 134, 50.1, 1, 0, 0, 0, 0);
DELETE FROM weenie_properties_generator WHERE object_Id = 999457;
INSERT INTO weenie_properties_generator (object_Id, probability, weenie_Class_Id, delay, init_Create, max_Create, when_Create, where_Create, stack_Size, palette_Id, shade, obj_Cell_Id, origin_X, origin_Y, origin_Z, angles_W, angles_X, angles_Y, angles_Z) VALUES
(999457, 0.333, 999440, 120, 1, 1, 4, 4, 1, 0, 0, 2088763422, 92, 134, 51.6, 1, 0, 0, 0),
(999457, 0.667, 999440, 120, 1, 1, 4, 4, 1, 0, 0, 2088763430, 100, 136, 51.6, 1, 0, 0, 0),
(999457, 1, 999440, 120, 1, 1, 4, 4, 1, 0, 0, 2088763430, 96, 130, 51.6, 1, 0, 0, 0);

USE ace_world;
DELETE FROM landblock_instance WHERE guid BETWEEN 999975 AND 999978;
INSERT INTO landblock_instance(guid,weenie_Class_Id,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z,is_Link_Child) VALUES (999975,999132,2088697893,108,96,50.1,1,0,0,0,0),
(999976,999453,2088697893,96,96,50.1,1,0,0,0,0),
(999977,999454,2038104101,96,96,60.1,1,0,0,0,0),
(999978,999455,2088697893,96,96,50.1,1,0,0,0,0);
DELETE FROM weenie_properties_generator WHERE object_Id IN(999453,999454,999455);
INSERT INTO weenie_properties_generator(object_Id,probability,weenie_Class_Id,delay,init_Create,max_Create,when_Create,where_Create,stack_Size,palette_Id,shade,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z) VALUES (999453,-1,999421,120,1,1,4,4,1,0,0,2105475086,44.0586,133.5293,53.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2105540609,6.5313,6.5313,53.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088763434,133.5293,44.0586,52.7274,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088763410,58.4707,44.0586,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071986233,185.4688,6.5313,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071920694,147.9414,133.5293,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071920691,147.9414,58.4707,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071855168,185.4688,185.4688,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088632343,58.4707,147.9414,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088632367,133.5293,147.9414,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2105409544,6.5313,185.4688,51.6,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2105475083,44.0586,58.4707,53.6,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104092,80,88,61.6,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697884,80,88,51.6,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104100,112,88,61.6,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697892,112,88,51.6,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104093,80,104,61.6,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697885,80,104,51.6,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104101,112,104,61.6,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697893,112,104,51.6,1,0,0,0);
