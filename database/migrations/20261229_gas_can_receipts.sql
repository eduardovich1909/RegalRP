-- Apply only to an authorized stopped server or disposable test database.
CREATE TABLE IF NOT EXISTS `gas_can_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int(11) NOT NULL,
  `target` int(11) NOT NULL CHECK (`target` IN (0,1,2)),
  `vehicle_id` int(11) NOT NULL,
  `org_id` int(11) NOT NULL,
  `plate` varchar(32) NOT NULL,
  `model` varchar(64) NOT NULL,
  `source_id` int(11) NOT NULL,
  `source_location` varchar(24) NOT NULL,
  `source_slot` int(11) NOT NULL,
  `source_data` varchar(46) NOT NULL,
  `count_before` int(11) NOT NULL,
  `count_after` int(11) NOT NULL,
  `fuel_before` int(11) NOT NULL,
  `fuel_after` int(11) NOT NULL,
  `persisted_fuel_before` int(11) NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_gas_can_actor` (`actor`,`published`),
  KEY `idx_gas_can_asset` (`plate`,`published`),
  CHECK (`actor`>0 AND `source_id`>0 AND `source_slot`>=0 AND `source_location` IN ('inventory','fastSlots')),
  CHECK (`count_before`-`count_after`=1 AND `count_after`>=0),
  CHECK (`fuel_before`>=0 AND `fuel_after`-`fuel_before` BETWEEN 1 AND 15 AND `fuel_after`<=500),
  CHECK ((`target`=0 AND `vehicle_id`=0 AND `org_id`=0 AND `persisted_fuel_before`=-1) OR
         (`target`=1 AND `vehicle_id`>0 AND `org_id`=0 AND `persisted_fuel_before`>=0) OR
         (`target`=2 AND `vehicle_id`=0 AND `org_id`>0 AND `persisted_fuel_before`>=0))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
