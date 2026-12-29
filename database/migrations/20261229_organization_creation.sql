-- Apply only to authorized stopped server or disposable DB.
CREATE TABLE IF NOT EXISTS `organization_creation_mutex` (`id` tinyint NOT NULL, PRIMARY KEY (`id`)) ENGINE=InnoDB;
INSERT IGNORE INTO `organization_creation_mutex` (`id`) VALUES (1);
CREATE TABLE IF NOT EXISTS `organization_creation_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int NOT NULL,
  `actor_login` varchar(50) NOT NULL,
  `actor_name` varchar(50) NOT NULL,
  `org_id` int NOT NULL,
  `org_name` varchar(30) NOT NULL,
  `crime` tinyint(1) NOT NULL,
  `price` int NOT NULL,
  `cash_before` int NOT NULL,
  `cash_after` int NOT NULL,
  `admin_level` int NOT NULL,
  `warns` int NOT NULL,
  `dimension_base` int NOT NULL,
  `ranks` text NOT NULL,
  `founded` datetime NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY (`operation`),
  KEY `ix_org_create_actor` (`actor`,`published`),
  KEY `ix_org_create_org` (`org_id`,`published`),
  CHECK (`actor`>0 AND `org_id`>0 AND `price`>=0 AND `cash_before`>=0 AND `cash_after`>=0 AND `cash_before`-`cash_after`=`price` AND `admin_level`>=0 AND `admin_level`<>1 AND `warns`=0 AND `dimension_base`>0 AND JSON_VALID(`ranks`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
