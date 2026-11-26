SELECT `key`, `value`, `description` FROM ace_shard.config_properties_boolean WHERE `key` LIKE '%train%' OR `key` LIKE '%acad%' OR `key` LIKE '%skip%' OR `key` LIKE '%hall%' OR `key` LIKE '%start%' OR `key` LIKE '%spawn%';

