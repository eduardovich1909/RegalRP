-- Apply only to an authorized stopped server or disposable test database.
CREATE TABLE IF NOT EXISTS `fraction_cargo_transfer_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int NOT NULL,
  `target_fraction` int NOT NULL,
  `fleet_fraction` int NOT NULL,
  `fleet_id` int NOT NULL,
  `plate` varchar(24) NOT NULL,
  `model` varchar(48) NOT NULL,
  `fleet_rank` int NOT NULL,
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
  `cargo_before` int NOT NULL,
  `cargo_after` int NOT NULL,
  `before_hash` char(64) NOT NULL,
  `after_hash` char(64) NOT NULL,
  `changes_json` text NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_cargo_actor_pending` (`actor`,`published`),
  KEY `idx_cargo_target_pending` (`target_fraction`,`published`),
  KEY `idx_cargo_plate_pending` (`plate`,`published`),
  CHECK (`actor`>0 AND `target_fraction` BETWEEN 1 AND 18 AND `fleet_fraction` BETWEEN 1 AND 18 AND `fleet_id`>0 AND `fleet_rank`>=0 AND `stock_epoch`>=0 AND `cargo_before`>=0 AND `cargo_after`>=0 AND
    `materials_baseline`>=0 AND `drugs_baseline`>=0 AND `medkits_baseline`>=0 AND `materials_before`>=0 AND `drugs_before`>=0 AND `medkits_before`>=0 AND
    `materials_after`>=0 AND `drugs_after`>=0 AND `medkits_after`>=0),
  CHECK ((`direction`=1 AND `cargo_after`-`cargo_before`=`amount`) OR (`direction`=2 AND `cargo_before`-`cargo_after`=`amount`)),
  CHECK ((`kind`=1 AND `drugs_before`=`drugs_after` AND `medkits_before`=`medkits_after` AND `materials_after`-`materials_before`=`cargo_before`-`cargo_after`) OR
     (`kind`=2 AND `materials_before`=`materials_after` AND `medkits_before`=`medkits_after` AND `drugs_after`-`drugs_before`=`cargo_before`-`cargo_after`) OR
     (`kind`=3 AND `materials_before`=`materials_after` AND `drugs_before`=`drugs_after` AND `medkits_after`-`medkits_before`=`cargo_before`-`cargo_after`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
