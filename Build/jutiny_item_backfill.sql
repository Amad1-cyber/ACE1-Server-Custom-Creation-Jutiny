-- Backfill properties that players' existing items are missing.
-- Items created while the incomplete world database was installed lack values such as
-- DefaultCombatStyle (int 46), which makes ACE refuse attacks ("illegally wielding").
-- Copies every property the item's world template has but the stored item doesn't.
-- Characters themselves are left alone. Run with the server stopped. Safe to re-run.
USE ace_shard;

CREATE TEMPORARY TABLE jutiny_items AS
  SELECT b.id, b.weenie_Class_Id FROM biota b WHERE b.id NOT IN (SELECT id FROM `character`);

INSERT IGNORE INTO biota_properties_int (object_Id, type, value)
  SELECT i.id, w.type, w.value FROM jutiny_items i JOIN ace_world.weenie_properties_int w ON w.object_Id = i.weenie_Class_Id
  WHERE NOT EXISTS (SELECT 1 FROM biota_properties_int x WHERE x.object_Id = i.id AND x.type = w.type);
INSERT IGNORE INTO biota_properties_int64 (object_Id, type, value)
  SELECT i.id, w.type, w.value FROM jutiny_items i JOIN ace_world.weenie_properties_int64 w ON w.object_Id = i.weenie_Class_Id
  WHERE NOT EXISTS (SELECT 1 FROM biota_properties_int64 x WHERE x.object_Id = i.id AND x.type = w.type);
INSERT IGNORE INTO biota_properties_float (object_Id, type, value)
  SELECT i.id, w.type, w.value FROM jutiny_items i JOIN ace_world.weenie_properties_float w ON w.object_Id = i.weenie_Class_Id
  WHERE NOT EXISTS (SELECT 1 FROM biota_properties_float x WHERE x.object_Id = i.id AND x.type = w.type);
INSERT IGNORE INTO biota_properties_bool (object_Id, type, value)
  SELECT i.id, w.type, w.value FROM jutiny_items i JOIN ace_world.weenie_properties_bool w ON w.object_Id = i.weenie_Class_Id
  WHERE NOT EXISTS (SELECT 1 FROM biota_properties_bool x WHERE x.object_Id = i.id AND x.type = w.type);
INSERT IGNORE INTO biota_properties_d_i_d (object_Id, type, value)
  SELECT i.id, w.type, w.value FROM jutiny_items i JOIN ace_world.weenie_properties_d_i_d w ON w.object_Id = i.weenie_Class_Id
  WHERE NOT EXISTS (SELECT 1 FROM biota_properties_d_i_d x WHERE x.object_Id = i.id AND x.type = w.type);
INSERT IGNORE INTO biota_properties_string (object_Id, type, value)
  SELECT i.id, w.type, w.value FROM jutiny_items i JOIN ace_world.weenie_properties_string w ON w.object_Id = i.weenie_Class_Id
  WHERE NOT EXISTS (SELECT 1 FROM biota_properties_string x WHERE x.object_Id = i.id AND x.type = w.type);

SELECT COUNT(*) items_checked,
       SUM(EXISTS (SELECT 1 FROM ace_world.weenie_properties_int w WHERE w.object_Id = i.weenie_Class_Id AND w.type = 46)
           AND NOT EXISTS (SELECT 1 FROM biota_properties_int x WHERE x.object_Id = i.id AND x.type = 46)) still_missing_combat_style
  FROM jutiny_items i;
