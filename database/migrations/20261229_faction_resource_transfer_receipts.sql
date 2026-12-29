-- Apply only to an authorized stopped server or disposable test database.
CREATE TABLE IF NOT EXISTS `faction_resource_transfer_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int NOT NULL,
  `fraction_id` int NOT NULL,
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
  KEY `idx_resource_actor_pending` (`actor`,`published`),
  KEY `idx_resource_fraction_pending` (`fraction_id`,`published`),
  CHECK (`actor`>0 AND `fraction_id` BETWEEN 1 AND 18 AND `stock_epoch`>=0 AND `inventory_before`>=0 AND `inventory_after`>=0 AND
    `materials_baseline`>=0 AND `drugs_baseline`>=0 AND `medkits_baseline`>=0 AND `materials_before`>=0 AND `drugs_before`>=0 AND `medkits_before`>=0 AND
    `materials_after`>=0 AND `drugs_after`>=0 AND `medkits_after`>=0),
  CHECK ((`direction`=1 AND `inventory_after`-`inventory_before`=`amount`) OR (`direction`=2 AND `inventory_before`-`inventory_after`=`amount`)),
  CHECK ((`kind`=1 AND `drugs_before`=`drugs_after` AND `medkits_before`=`medkits_after` AND `materials_after`-`materials_before`=`inventory_before`-`inventory_after`) OR
     (`kind`=2 AND `materials_before`=`materials_after` AND `medkits_before`=`medkits_after` AND `drugs_after`-`drugs_before`=`inventory_before`-`inventory_after`) OR
     (`kind`=3 AND `materials_before`=`materials_after` AND `drugs_before`=`drugs_after` AND `medkits_after`-`medkits_before`=`inventory_before`-`inventory_after`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
