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
