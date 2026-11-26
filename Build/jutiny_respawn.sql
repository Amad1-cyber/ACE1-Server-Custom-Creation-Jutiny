-- Jutiny respawn timing: every Jutiny generator that spawns a creature brings it back 120 s after
-- it dies (corpse 60 s + respawn wait 60 s, generator checks every 2 s). Apply LAST, after every other
-- jutiny_*.sql, since those files still carry their own delays. Chests and item generators are untouched.
-- Corpses rotting after 60 s is the JutinyRules mod (MonsterCorpseRot), not SQL.
USE ace_world;

UPDATE weenie_properties_generator g
JOIN weenie w ON w.class_Id = g.weenie_Class_Id
SET g.delay = 120, g.when_Create = 4
WHERE g.object_Id BETWEEN 999000 AND 999999 AND w.type = 10;

INSERT INTO weenie_properties_float (object_Id, type, value)
SELECT DISTINCT g.object_Id, 41, 2
FROM weenie_properties_generator g
JOIN weenie w ON w.class_Id = g.weenie_Class_Id
WHERE g.object_Id BETWEEN 999000 AND 999999 AND w.type = 10
ON DUPLICATE KEY UPDATE value = 2;
