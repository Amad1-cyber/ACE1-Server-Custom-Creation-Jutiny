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
-- Dagger strikes up to three times (thrust/slash, double and triple, like the retail Poniard);
-- wand: +10% mana conversion; bow: +70% range (63 m -> 108 m; range = velocity^2 / g, and
-- JutinyRules lifts ACE's 77.7 m player range cap for this bow only).
CALL jutiny_set('int',999501,47,'486');
CALL jutiny_set('float',999502,144,'0.10');
CALL jutiny_set('float',999503,26,'32.47');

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
CALL jutiny_set('string',999430,1,'''Chickens''');
CALL jutiny_set('string',999430,20,'''Chickens''');
CALL jutiny_set('string',999430,16,'''Chickens protected by the towns. Killing them reduces alignment by 100.''');
CALL jutiny_set('bool',999430,19,'1'); CALL jutiny_set('int',999430,67,'1'); CALL jutiny_set('int',999430,146,'0');
DELETE FROM weenie_properties_create_list WHERE object_Id=999430;
-- The retail chicken is also a spring-event generator of chicks; the holy chicken is not.
DELETE FROM weenie_properties_generator WHERE object_Id=999430;
DELETE FROM weenie_properties_int WHERE object_Id=999430 AND type IN(81,82);
DELETE FROM weenie_properties_string WHERE object_Id=999430 AND type=34;

CALL jutiny_clone(999451,999453,'blue_drudge_miutus_generator_jutiny',1);
-- One camp of three in each of the four landblocks around Miutus (see MiutusExpansion).
CALL jutiny_set('int',999453,81,'3'); CALL jutiny_set('int',999453,82,'3'); CALL jutiny_set('float',999453,41,'30'); CALL jutiny_set('float',999453,43,'25');
CALL jutiny_clone(999451,999454,'holy_chicken_vogus_generator_jutiny',1);
CALL jutiny_set('int',999454,81,'4'); CALL jutiny_set('int',999454,82,'4'); CALL jutiny_set('float',999454,41,'30');
CALL jutiny_clone(999454,999455,'holy_chicken_miutus_generator_jutiny',1);
CALL jutiny_set('string',999453,1,'''Miutus Blue Drudge Generator''');
CALL jutiny_set('string',999454,1,'''Vogus Holy Chicken Generator''');
CALL jutiny_set('string',999455,1,'''Miutus Holy Chicken Generator''');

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
-- Worn armor is coloured from its clothing table by PaletteTemplate (palette rows on the item
-- are ignored); every leather table has template 91, a deep royal blue.
DELETE FROM weenie_properties_palette WHERE object_Id BETWEEN 999800 AND 999808;
DELETE FROM weenie_properties_int WHERE object_Id BETWEEN 999800 AND 999808 AND type=3;
INSERT INTO weenie_properties_int(object_Id,type,value) SELECT class_Id,3,91 FROM weenie WHERE class_Id BETWEEN 999800 AND 999808;
DELETE FROM weenie_properties_string WHERE object_Id BETWEEN 999800 AND 999808 AND type=16;
INSERT INTO weenie_properties_string(object_Id,type,value) SELECT class_Id,16,'Blue leather Bluemy Armor. Armor Level 150. Attuned and non-droppable; retained on death. A gift from Moku of Miutus.' FROM weenie WHERE class_Id BETWEEN 999800 AND 999808;

INSERT INTO quest(name,min_Delta,max_Solves,message) VALUES
 ('JutinyMokuStarted',2000000000,1,'Moku needs ten Drudge Cabbages'),
 ('JutinyMokuPaid',2000000000,1,'Ten Drudge Cabbages delivered'),
 ('JutinyMokuArmor',0,9,'Bluemy Armor pieces delivered'),
 ('JutinyMokuDone',2000000000,1,'Moku awarded two levels and Bluemy Armor')
ON DUPLICATE KEY UPDATE min_Delta=VALUES(min_Delta),max_Solves=VALUES(max_Solves),message=VALUES(message);

DROP PROCEDURE jutiny_clone; DROP PROCEDURE jutiny_banderling_body; DROP PROCEDURE jutiny_set;

