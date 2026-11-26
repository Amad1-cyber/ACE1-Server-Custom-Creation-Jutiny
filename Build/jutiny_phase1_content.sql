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
