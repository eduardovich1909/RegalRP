-- Apply only to an authorized stopped server or a disposable test DB.
CREATE TABLE IF NOT EXISTS `station_fuel_receipts` (
  `operation` char(32) NOT NULL,
  `buyer` int(11) NOT NULL,
  `biz_id` int(11) NOT NULL,
  `target` int(11) NOT NULL CHECK (`target` IN (0,1,2)),
  `vehicle_id` int(11) NOT NULL,
  `org_id` int(11) NOT NULL,
  `plate` varchar(32) NOT NULL,
  `model` varchar(64) NOT NULL,
  `price` int(11) NOT NULL CHECK (`price`>0),
  `liters` int(11) NOT NULL CHECK (`liters`>0),
  `fuel_before` int(11) NOT NULL,
  `fuel_after` int(11) NOT NULL,
  `persisted_fuel_before` int(11) NOT NULL,
  `buyer_before` int(11) NOT NULL,
  `buyer_after` int(11) NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_station_fuel_buyer` (`buyer`,`published`),
  KEY `idx_station_fuel_asset` (`plate`,`published`),
  CHECK (`buyer`>0 AND `biz_id`>=0 AND `buyer_before`-`buyer_after`=`price` AND `buyer_after`>=0),
  CHECK (`fuel_before`>=0 AND `fuel_after`-`fuel_before`=`liters` AND `fuel_after`<=500),
  CHECK ((`target`=0 AND `vehicle_id`=0 AND `org_id`=0 AND `persisted_fuel_before`=-1) OR
         (`target`=1 AND `vehicle_id`>0 AND `org_id`=0 AND `persisted_fuel_before`>=0) OR
         (`target`=2 AND `vehicle_id`=0 AND `org_id`>0 AND `persisted_fuel_before`>=0))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
