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

-- Story phase 1. Run via Apply-StoryPhase1.ps1, after the Vogus content.
-- The deployment runner prepends the established Jutiny clone/set procedures.
USE ace_world;

CALL jutiny_clone(999110,999130,'mintu_jutiny',10);
CALL jutiny_set('string',999130,1,'''Mintu''');
CALL jutiny_set('string',999130,16,'''A black banderling of Vogus. Speak to Mintu about the Bogu Drudge ruins.''');
CALL jutiny_set('float',999130,39,'1.1');
CALL jutiny_clone(999110,999131,'miutus_banderling_jutiny',10);
CALL jutiny_set('string',999131,1,'''Miutus Villager''');
CALL jutiny_set('float',999131,39,'1.1');
DELETE FROM weenie_properties_palette WHERE object_Id IN(999130,999131);
INSERT INTO weenie_properties_palette(object_Id,sub_Palette_Id,offset,length) VALUES
  (999130,0x0400FF00,0,0),(999131,0x0400FF00,0,0);

-- Drudge Skulker body and combat, raised modestly from level 8 to level 10.
CALL jutiny_clone(7,999420,'bogu_drudge_jutiny',10);
CALL jutiny_set('string',999420,1,'''Bogu Drudge''');
CALL jutiny_set('string',999420,20,'''Bogu Drudges''');
CALL jutiny_set('string',999420,16,'''A black drudge haunting the ruined arches northeast of Vogus. Level 10.''');
CALL jutiny_set('string',999420,45,'''JutinyBoguKills''');
CALL jutiny_set('int',999420,25,'10');
CALL jutiny_set('int',999420,146,'1500');
CALL jutiny_set('bool',999420,19,'1');
CALL jutiny_set('d_i_d',999420,4,'0x30000004');
DELETE FROM weenie_properties_palette WHERE object_Id=999420;
INSERT INTO weenie_properties_palette(object_Id,sub_Palette_Id,offset,length) VALUES(999420,0x0400FF00,0,0);
UPDATE weenie_properties_attribute_2nd SET init_Level=30,current_Level=60 WHERE object_Id=999420 AND type=1;

-- An inert visible pool. The server mod supplies restoration on use.
CALL jutiny_clone(165,999710,'miutus_healing_pool_jutiny',1);
CALL jutiny_set('string',999710,1,'''Miutus Healing Pool''');
CALL jutiny_set('string',999710,16,'''Use the healing waters to restore health, stamina and mana.''');
CALL jutiny_set('int',999710,16,'32');
CALL jutiny_set('float',999710,54,'5');
DELETE FROM weenie_properties_d_i_d WHERE object_Id=999710 AND type=28;
DELETE FROM weenie_properties_generator WHERE object_Id=999710;

CALL jutiny_clone(999451,999452,'bogu_drudge_ruins_generator_jutiny',1);
CALL jutiny_set('int',999452,81,'10'); CALL jutiny_set('int',999452,82,'10');
CALL jutiny_set('float',999452,41,'30');
DELETE FROM weenie_properties_generator WHERE object_Id=999452;

INSERT INTO quest(name,min_Delta,max_Solves,message) VALUES
 ('JutinyMintuStarted',2000000000,1,'Mintu asked for ten Bogu Drudges'),
 ('JutinyBoguKills',0,10,'Bogu Drudges slain for Mintu'),
 ('JutinyMintuDone',2000000000,1,'Mintu rewarded the Bogu Drudge hunt and revealed Miutus')
ON DUPLICATE KEY UPDATE min_Delta=VALUES(min_Delta),max_Solves=VALUES(max_Solves),message=VALUES(message);

-- Talk -> completed? -> started? -> ten kills? All reward actions run without
-- delays and the done stamp comes first, so a repeated click cannot pay twice.
INSERT INTO weenie_properties_emote(object_Id,category,probability) VALUES(999130,7,1); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message) VALUES
 (@e,0,12,0,1,NULL),(@e,1,21,0,1,'JutinyMintuDone');
INSERT INTO weenie_properties_emote(object_Id,category,probability,quest) VALUES(999130,12,1,'JutinyMintuDone'); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message) VALUES
 (@e,0,10,0,1,'Your help will be remembered. Miutus lies northeast of the ruins: seek the village of ten houses and the healing pool.');
INSERT INTO weenie_properties_emote(object_Id,category,probability,quest) VALUES(999130,13,1,'JutinyMintuDone'); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message) VALUES(@e,0,21,0,1,'JutinyMintuStarted');
INSERT INTO weenie_properties_emote(object_Id,category,probability,quest) VALUES(999130,13,1,'JutinyMintuStarted'); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message,amount,stat) VALUES
 (@e,0,10,0,1,'I am Mintu. Black Bogu Drudges have occupied the ruined stone arches northeast of Vogus. Each is level 10.',NULL,NULL),
 (@e,1,10,0,1,'Slay ten of them, then return to me. I offer 10,000 experience, and helping Vogus will improve your alignment.',NULL,NULL),
 (@e,2,22,0,1,'JutinyMintuStarted',NULL,NULL),
 (@e,3,70,0,1,'JutinyBoguKills',0,NULL),
 (@e,4,119,0,1,NULL,NULL,1003);
INSERT INTO weenie_properties_emote(object_Id,category,probability,quest) VALUES(999130,12,1,'JutinyMintuStarted'); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message,min,max) VALUES(@e,0,30,0,1,'JutinyBoguKills',10,999);
INSERT INTO weenie_properties_emote(object_Id,category,probability,quest) VALUES(999130,13,1,'JutinyBoguKills'); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message) VALUES
 (@e,0,10,0,1,'The ruins still need clearing. Slay ten Bogu Drudges northeast of Vogus, then return here for your reward.');
INSERT INTO weenie_properties_emote(object_Id,category,probability,quest) VALUES(999130,12,1,'JutinyBoguKills'); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message,amount_64,display) VALUES
 (@e,0,22,0,1,'JutinyMintuDone',NULL,NULL),
 (@e,1,2,0,1,NULL,10000,1),
 (@e,2,10,0,1,'Ten Bogu Drudges defeated! You have earned 10,000 experience and the gratitude of Vogus.',NULL,NULL),
 (@e,3,10,0,1,'Travel northeast beyond the ruins to Miutus, a peaceful village of black banderlings. Ten houses surround a healing pool; use its waters to recover.',NULL,NULL);

INSERT INTO weenie_properties_emote(object_Id,category,probability) VALUES(999131,7,1); SET @e=LAST_INSERT_ID();
INSERT INTO weenie_properties_emote_action(emote_Id,`order`,type,delay,extent,message) VALUES
 (@e,0,10,0,1,'Welcome to Miutus, traveler. Rest among our ten houses and use the healing pool in the square. Mintu in Vogus is a friend of our village.');

DROP PROCEDURE jutiny_clone; DROP PROCEDURE jutiny_banderling_body; DROP PROCEDURE jutiny_set;

USE ace_world;
DELETE FROM landblock_instance WHERE guid BETWEEN 999950 AND 999974;
INSERT INTO landblock_instance (guid,weenie_Class_Id,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z,is_Link_Child) VALUES (999950,999130,2038104093,88,104,60,1,0,0,0,0),
(999951,999710,2088697893,96,96,50,1,0,0,0,0),
(999952,999131,2088697867,40,52,50,1,0,0,0,0),
(999953,999131,2088697883,76,52,50,1,0,0,0,0),
(999954,999131,2088697891,112,52,50,1,0,0,0,0),
(999955,999131,2088697907,148,52,50,1,0,0,0,0),
(999956,999131,2088697869,40,108,50,1,0,0,0,0),
(999957,999131,2088697909,148,108,50,1,0,0,0,0),
(999958,999131,2088697871,40,164,50,1,0,0,0,0),
(999959,999131,2088697887,76,164,50,1,0,0,0,0),
(999960,999131,2088697895,112,164,50,1,0,0,0,0),
(999961,999131,2088697911,148,164,50,1,0,0,0,0),
(999962,999452,2071789605,96,96,54,1,0,0,0,0),
(999963,252,2071789621,150,96,54,1,0,0,0,0),
(999964,252,2071789614,134.184,134.184,54,0.924,0,0,0.383,0),
(999965,252,2071789607,96,150,54,0.707,0,0,0.707,0),
(999966,252,2071789590,57.816,134.184,54,0.383,0,0,0.924,0),
(999967,252,2071789580,42,96,54,-0,0,0,1,0),
(999968,252,2071789587,57.816,57.816,54,-0.383,0,0,0.924,0),
(999969,252,2071789602,96,42,54,-0.707,0,0,0.707,0),
(999970,252,2071789611,134.184,57.816,54,-0.924,0,0,0.383,0),
(999971,12097,2071789588,65,72,54,1,0,0,0,0),
(999972,12097,2071789596,85,72,54,1,0,0,0,0),
(999973,12097,2071789604,105,72,54,1,0,0,0,0),
(999974,12097,2071789612,125,72,54,1,0,0,0,0);
DELETE FROM weenie_properties_generator WHERE object_Id=999452;
INSERT INTO weenie_properties_generator (object_Id,probability,weenie_Class_Id,delay,init_Create,max_Create,when_Create,where_Create,stack_Size,palette_Id,shade,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z) VALUES
(999452,0.1,999420,120,1,1,4,4,1,0,0,2071789613,126,96,54,1,0,0,0),
(999452,0.2,999420,120,1,1,4,4,1,0,0,2071789613,120.271,113.634,54,1,0,0,0),
(999452,0.3,999420,120,1,1,4,4,1,0,0,2071789606,105.271,124.532,54,1,0,0,0),
(999452,0.4,999420,120,1,1,4,4,1,0,0,2071789598,86.729,124.532,54,1,0,0,0),
(999452,0.5,999420,120,1,1,4,4,1,0,0,2071789589,71.729,113.634,54,1,0,0,0),
(999452,0.6,999420,120,1,1,4,4,1,0,0,2071789589,66,96,54,1,0,0,0),
(999452,0.7,999420,120,1,1,4,4,1,0,0,2071789588,71.729,78.366,54,1,0,0,0),
(999452,0.8,999420,120,1,1,4,4,1,0,0,2071789595,86.73,67.468,54,1,0,0,0),
(999452,0.9,999420,120,1,1,4,4,1,0,0,2071789603,105.271,67.468,54,1,0,0,0),
(999452,1,999420,120,1,1,4,4,1,0,0,2071789612,120.271,78.366,54,1,0,0,0);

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

-- Run with the established Jutiny clone/set procedures, after Phase 1 content.
USE ace_world;

-- Qyi's nominal damage is 2-10. Gold restriction particles attach to the item.
CALL jutiny_set('int',999501,44,'10'); CALL jutiny_set('float',999501,22,'0.8');
CALL jutiny_set('int',999502,44,'10'); CALL jutiny_set('float',999502,22,'0.8');
CALL jutiny_set('int',999503,44,'10'); CALL jutiny_set('float',999503,22,'0.8'); CALL jutiny_set('float',999503,63,'1');
CALL jutiny_set('d_i_d',999501,22,'0x34000004'); CALL jutiny_set('d_i_d',999501,30,'154'); CALL jutiny_set('float',999501,77,'1');
CALL jutiny_set('d_i_d',999502,22,'0x34000004'); CALL jutiny_set('d_i_d',999502,30,'154'); CALL jutiny_set('float',999502,77,'1');
CALL jutiny_set('d_i_d',999503,22,'0x34000004'); CALL jutiny_set('d_i_d',999503,30,'154'); CALL jutiny_set('float',999503,77,'1');
CALL jutiny_set('string',999501,16,'''A Qyi blade glowing yellow with stored light. Base damage: 2-10.''');
CALL jutiny_set('string',999502,16,'''A Qyi crystal wand glowing yellow with stored light. Nominal projectile damage: 2-10 before spell modifiers.''');
CALL jutiny_set('string',999503,16,'''A Qyi heartwood bow glowing yellow with stored light. Base damage: 2-10 before combat modifiers.''');

CALL jutiny_clone(999420,999421,'blue_drudge_miutus_jutiny',10);
CALL jutiny_set('string',999421,1,'''Blue Drudge''');
CALL jutiny_set('string',999421,20,'''Blue Drudges''');
CALL jutiny_set('string',999421,16,'''A blue drudge roaming outside Miutus. It carries a Drudge Cabbage sought by Moku.''');
DELETE FROM weenie_properties_string WHERE object_Id=999421 AND type=45;
DELETE FROM weenie_properties_palette WHERE object_Id=999421;
INSERT INTO weenie_properties_palette(object_Id,sub_Palette_Id,offset,length) VALUES(999421,0x0400FF01,0,0);
DELETE FROM weenie_properties_create_list WHERE object_Id=999421;
INSERT INTO weenie_properties_create_list(object_Id,destination_Type,weenie_Class_Id,stack_Size,palette,shade,try_To_Bond) VALUES(999421,9,999720,1,0,1,0);

CALL jutiny_clone(260,999720,'drudge_cabbage_jutiny',18);
CALL jutiny_set('string',999720,1,'''Drudge Cabbage''');
CALL jutiny_set('string',999720,20,'''Drudge Cabbages''');
CALL jutiny_set('string',999720,16,'''A cabbage gathered from a blue drudge. Bring ten to Moku in Miutus for two levels of experience and a Bluemy Armor set.''');
CALL jutiny_set('int',999720,16,'1'); -- Quest produce cannot be eaten.
CALL jutiny_set('int',999720,33,'1'); CALL jutiny_set('int',999720,114,'1');
DELETE FROM weenie_properties_d_i_d WHERE object_Id=999720 AND type IN(28,38);

-- Moku is a friendly drudge; black banderlings remain the village dwellers.
CALL jutiny_clone(999420,999132,'moku_miutus_jutiny',10);
CALL jutiny_set('string',999132,1,'''Moku''');
CALL jutiny_set('string',999132,16,'''Moku the drudge lives in Miutus. He wants ten Drudge Cabbages from the blue drudges outside the village.''');
CALL jutiny_set('bool',999132,19,'0'); CALL jutiny_set('int',999132,67,'1'); CALL jutiny_set('int',999132,16,'32'); CALL jutiny_set('int',999132,134,'16');
DELETE FROM weenie_properties_string WHERE object_Id=999132 AND type=45;
DELETE FROM weenie_properties_create_list WHERE object_Id=999132;

CALL jutiny_clone(24937,999430,'holy_test_chicken_jutiny',10);
CALL jutiny_set('string',999430,1,'''Holy Test Chicken''');
CALL jutiny_set('string',999430,20,'''Holy Test Chickens''');
CALL jutiny_set('string',999430,16,'''A holy chicken protected by the towns. Killing it reduces alignment by 100.''');
CALL jutiny_set('bool',999430,19,'1'); CALL jutiny_set('int',999430,67,'1'); CALL jutiny_set('int',999430,146,'0');
DELETE FROM weenie_properties_create_list WHERE object_Id=999430;

CALL jutiny_clone(999451,999453,'blue_drudge_miutus_generator_jutiny',1);
CALL jutiny_set('int',999453,81,'12'); CALL jutiny_set('int',999453,82,'12'); CALL jutiny_set('float',999453,41,'30');
CALL jutiny_clone(999451,999454,'holy_chicken_vogus_generator_jutiny',1);
CALL jutiny_set('int',999454,81,'4'); CALL jutiny_set('int',999454,82,'4'); CALL jutiny_set('float',999454,41,'30');
CALL jutiny_clone(999454,999455,'holy_chicken_miutus_generator_jutiny',1);

-- Nine independent leather pieces cover head, chest, abdomen, both arm segments,
-- hands, both leg segments and feet. Attuned prevents trade/drop; bonded keeps on death.
CALL jutiny_clone(45,999800,'bluemy_cap_jutiny',2); CALL jutiny_set('string',999800,1,'''Bluemy Cap''');
CALL jutiny_clone(39,999801,'bluemy_breastplate_jutiny',2); CALL jutiny_set('string',999801,1,'''Bluemy Breastplate''');
CALL jutiny_clone(60,999802,'bluemy_girth_jutiny',2); CALL jutiny_set('string',999802,1,'''Bluemy Girth''');
CALL jutiny_clone(86,999803,'bluemy_pauldrons_jutiny',2); CALL jutiny_set('string',999803,1,'''Bluemy Pauldrons''');
CALL jutiny_clone(36,999804,'bluemy_bracers_jutiny',2); CALL jutiny_set('string',999804,1,'''Bluemy Bracers''');
CALL jutiny_clone(56,999805,'bluemy_gauntlets_jutiny',2); CALL jutiny_set('string',999805,1,'''Bluemy Gauntlets''');
CALL jutiny_clone(109,999806,'bluemy_tassets_jutiny',2); CALL jutiny_set('string',999806,1,'''Bluemy Tassets''');
CALL jutiny_clone(65,999807,'bluemy_greaves_jutiny',2); CALL jutiny_set('string',999807,1,'''Bluemy Greaves''');
CALL jutiny_clone(115,999808,'bluemy_boots_jutiny',2); CALL jutiny_set('string',999808,1,'''Bluemy Boots''');
DELETE FROM weenie_properties_int WHERE object_Id BETWEEN 999800 AND 999808 AND type IN(28,33,114);
INSERT INTO weenie_properties_int(object_Id,type,value) SELECT class_Id,28,150 FROM weenie WHERE class_Id BETWEEN 999800 AND 999808;
INSERT INTO weenie_properties_int(object_Id,type,value) SELECT class_Id,33,1 FROM weenie WHERE class_Id BETWEEN 999800 AND 999808;
INSERT INTO weenie_properties_int(object_Id,type,value) SELECT class_Id,114,1 FROM weenie WHERE class_Id BETWEEN 999800 AND 999808;
DELETE FROM weenie_properties_palette WHERE object_Id BETWEEN 999800 AND 999808;
INSERT INTO weenie_properties_palette(object_Id,sub_Palette_Id,offset,length) SELECT class_Id,0x0400FF01,0,0 FROM weenie WHERE class_Id BETWEEN 999800 AND 999808;
DELETE FROM weenie_properties_string WHERE object_Id BETWEEN 999800 AND 999808 AND type=16;
INSERT INTO weenie_properties_string(object_Id,type,value) SELECT class_Id,16,'Blue leather Bluemy Armor. Armor Level 150. Attuned and non-droppable; retained on death. A gift from Moku of Miutus.' FROM weenie WHERE class_Id BETWEEN 999800 AND 999808;

INSERT INTO quest(name,min_Delta,max_Solves,message) VALUES
 ('JutinyMokuStarted',2000000000,1,'Moku needs ten Drudge Cabbages'),
 ('JutinyMokuPaid',2000000000,1,'Ten Drudge Cabbages delivered'),
 ('JutinyMokuArmor',0,9,'Bluemy Armor pieces delivered'),
 ('JutinyMokuDone',2000000000,1,'Moku awarded two levels and Bluemy Armor')
ON DUPLICATE KEY UPDATE min_Delta=VALUES(min_Delta),max_Solves=VALUES(max_Solves),message=VALUES(message);

DROP PROCEDURE jutiny_clone; DROP PROCEDURE jutiny_banderling_body; DROP PROCEDURE jutiny_set;

USE ace_world;
DELETE FROM landblock_instance WHERE guid BETWEEN 999975 AND 999978;
INSERT INTO landblock_instance(guid,weenie_Class_Id,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z,is_Link_Child) VALUES (999975,999132,2088697893,108,96,50.1,1,0,0,0,0),
(999976,999453,2088697893,96,96,50.1,1,0,0,0,0),
(999977,999454,2038104101,96,96,60.1,1,0,0,0,0),
(999978,999455,2088697893,96,96,50.1,1,0,0,0,0);
DELETE FROM weenie_properties_generator WHERE object_Id IN(999453,999454,999455);
INSERT INTO weenie_properties_generator(object_Id,probability,weenie_Class_Id,delay,init_Create,max_Create,when_Create,where_Create,stack_Size,palette_Id,shade,obj_Cell_Id,origin_X,origin_Y,origin_Z,angles_W,angles_X,angles_Y,angles_Z) VALUES (999453,-1,999421,120,1,1,4,4,1,0,0,2105475086,44.0586,133.5293,52.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2105540609,6.5313,6.5313,52.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088763434,133.5293,44.0586,51.2274,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088763410,58.4707,44.0586,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071986233,185.4688,6.5313,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071920694,147.9414,133.5293,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071920691,147.9414,58.4707,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2071855168,185.4688,185.4688,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088632343,58.4707,147.9414,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2088632367,133.5293,147.9414,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2105409544,6.5313,185.4688,50.1,1,0,0,0),
(999453,-1,999421,120,1,1,4,4,1,0,0,2105475083,44.0586,58.4707,52.1,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104092,80,88,60.1,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697884,80,88,50.1,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104100,112,88,60.1,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697892,112,88,50.1,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104093,80,104,60.1,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697885,80,104,50.1,1,0,0,0),
(999454,-1,999430,120,1,1,4,4,1,0,0,2038104101,112,104,60.1,1,0,0,0),
(999455,-1,999430,120,1,1,4,4,1,0,0,2088697893,112,104,50.1,1,0,0,0);
