SELECT object_Id, position_Type, HEX(obj_Cell_Id), origin_X, origin_Y, origin_Z 
FROM ace_world.weenie_properties_position 
WHERE object_Id = 4 OR HEX(obj_Cell_Id) LIKE '8602%';

