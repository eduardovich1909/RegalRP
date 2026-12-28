-- One outstanding paid appearance edit per character. Name mutex shared with creation/rename.
CREATE TABLE IF NOT EXISTS `creator_entitlements` (
  `uuid` int NOT NULL,
  `login` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
  `pending` tinyint(1) NOT NULL,
  `purchased_at` datetime NOT NULL,
  PRIMARY KEY (`uuid`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
CREATE TABLE IF NOT EXISTS `character_name_locks` (
  `name` varchar(50) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  PRIMARY KEY (`name`)
) ENGINE=InnoDB;
