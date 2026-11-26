SELECT b.id, b.weenie_Class_Id, p.position_Type, HEX(p.obj_Cell_Id), p.origin_X, p.origin_Y, p.origin_Z 
FROM ace_shard.biota b 
JOIN ace_shard.biota_properties_position p ON b.id = p.object_Id 
WHERE b.id IN (1342177281, 1342177282);

