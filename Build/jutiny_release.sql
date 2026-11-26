START TRANSACTION;
INSERT INTO ace_shard.config_properties_string(`key`,value,description) VALUES
('server_motd','Welcome to Jutiny v0.05 [Build 6]!

Northeast Commons: 20 cottages, 500 pyreals each. No rent or extra purchase items. Find the walled settlement in northeast Jutiny.

Okrog''s Graveyard: speak to green Okrog inside Miutus''s southwest cottage. Defeat all 30 graveyard zombies and the human Necromancer, then return for the Sword of Obedience: 15-40 damage, speed 10, attuned and bonded, with light and flame particles.

New object models and castle walls around Vogus and Miutus. Enemy corpses last one minute, followed by a further minute before respawn.','Jutiny character login message'),
('popup_header','Jutiny v0.05 [Build 6]','Jutiny welcome header'),
('popup_motd','Welcome to Jutiny v0.05 [Build 6]!

Northeast Commons: 20 cottages, 500 pyreals each. No rent or extra purchase items. Find the walled settlement in northeast Jutiny.

Okrog''s Graveyard: speak to green Okrog inside Miutus''s southwest cottage. Defeat all 30 graveyard zombies and the human Necromancer, then return for the Sword of Obedience: 15-40 damage, speed 10, attuned and bonded, with light and flame particles.

New object models and castle walls around Vogus and Miutus. Enemy corpses last one minute, followed by a further minute before respawn.','Jutiny login welcome and release notes'),
('popup_welcome','Welcome to Jutiny v0.05 [Build 6]! Speak to Bogu atop the starting tower to begin your escape. Explore Vogus and Miutus, and visit green Okrog inside Miutus''s southwest cottage for his graveyard quest.','Jutiny new-character welcome')
ON DUPLICATE KEY UPDATE value=VALUES(value);
UPDATE ace_world.version SET base_Version='0.05',patch_Version='6',last_Modified=NOW() WHERE id=1;
COMMIT;