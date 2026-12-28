-- Apply only to an authorized stopped server or a disposable test DB.
CREATE TABLE IF NOT EXISTS `fraction_fuel_budget_days` (
  `fraction_id` int(11) NOT NULL,
  `day_key` int(11) NOT NULL DEFAULT 0 CHECK (`day_key`>=0),
  PRIMARY KEY (`fraction_id`),
  CHECK (`fraction_id` IN (6,7,8,9,14,15,18))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
INSERT IGNORE INTO `fraction_fuel_budget_days` (`fraction_id`,`day_key`) VALUES (6,0),(7,0),(8,0),(9,0),(14,0),(15,0),(18,0);
CREATE TABLE IF NOT EXISTS `government_station_fuel_receipts` (
  `operation` char(32) NOT NULL,
  `buyer` int(11) NOT NULL,
  `biz_id` int(11) NOT NULL,
  `fraction_id` int(11) NOT NULL CHECK (`fraction_id` IN (6,7,8,9,14,15,18)),
  `plate` varchar(32) NOT NULL,
  `model` varchar(64) NOT NULL,
  `price` int(11) NOT NULL CHECK (`price`>0),
  `liters` int(11) NOT NULL CHECK (`liters`>0),
  `fuel_before` int(11) NOT NULL,
  `fuel_after` int(11) NOT NULL,
  `budget_before` int(11) NOT NULL,
  `budget_after` int(11) NOT NULL,
  `day_key` int(11) NOT NULL,
  `city_before` int(11) NOT NULL,
  `city_after` int(11) NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_gov_station_buyer` (`buyer`,`published`),
  KEY `idx_gov_station_asset` (`plate`,`published`),
  CHECK (`buyer`>0 AND `biz_id`>=0 AND `day_key`>0),
  CHECK (`fuel_before`>=0 AND `fuel_after`-`fuel_before`=`liters` AND `fuel_after`<=500),
  CHECK (`budget_before`-`budget_after`=`price` AND `budget_after`>=0 AND `city_before`-`city_after`=`price`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
