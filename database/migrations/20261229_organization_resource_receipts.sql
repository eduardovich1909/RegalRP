-- Apply only to an authorized stopped server or disposable test database.
CREATE TABLE IF NOT EXISTS `organization_resource_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int NOT NULL,
  `org_id` int NOT NULL,
  `owner_uuid` int NOT NULL,
  `actor_login` varchar(50) NOT NULL,
  `actor_name` varchar(100) NOT NULL,
  `office_upgrade` int NOT NULL,
  `kind` int NOT NULL CHECK (`kind` IN (1,2,3)),
  `direction` int NOT NULL CHECK (`direction` IN (1,2)),
  `amount` int NOT NULL CHECK (`amount`>0),
  `stock_epoch` bigint NOT NULL,
  `materials_baseline` int NOT NULL,
  `drugs_baseline` int NOT NULL,
  `medkits_baseline` int NOT NULL,
  `materials_before` int NOT NULL,
  `drugs_before` int NOT NULL,
  `medkits_before` int NOT NULL,
  `materials_after` int NOT NULL,
  `drugs_after` int NOT NULL,
  `medkits_after` int NOT NULL,
  `inventory_before` int NOT NULL,
  `inventory_after` int NOT NULL,
  `before_hash` char(64) NOT NULL,
  `after_hash` char(64) NOT NULL,
  `changes_json` text NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_org_resource_actor_pending` (`actor`,`published`),
  KEY `idx_org_resource_org_pending` (`org_id`,`published`),
  CHECK (`owner_uuid`>0 AND `office_upgrade` BETWEEN 0 AND 2 AND `actor`>0 AND `org_id`>0 AND `stock_epoch`>=0 AND `inventory_before`>=0 AND `inventory_after`>=0 AND
    `materials_baseline`>=0 AND `drugs_baseline`>=0 AND `medkits_baseline`>=0 AND `materials_before`>=0 AND `drugs_before`>=0 AND `medkits_before`>=0 AND
    `materials_after`>=0 AND `drugs_after`>=0 AND `medkits_after`>=0),
  CHECK (`direction`<>2 OR `kind`<>1 OR `materials_after`<=50000),
  CHECK (`direction`<>2 OR `kind`<>2 OR `drugs_after`<=10000),
  CHECK ((`direction`=1 AND `inventory_after`-`inventory_before`=`amount`) OR (`direction`=2 AND `inventory_before`-`inventory_after`=`amount`)),
  CHECK ((`kind`=1 AND `drugs_before`=`drugs_after` AND `medkits_before`=`medkits_after` AND `materials_after`-`materials_before`=`inventory_before`-`inventory_after`) OR
     (`kind`=2 AND `materials_before`=`materials_after` AND `medkits_before`=`medkits_after` AND `drugs_after`-`drugs_before`=`inventory_before`-`inventory_after`) OR
     (`kind`=3 AND `materials_before`=`materials_after` AND `drugs_before`=`drugs_after` AND `medkits_after`-`medkits_before`=`inventory_before`-`inventory_after`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
