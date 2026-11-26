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
