CREATE TABLE IF NOT EXISTS `inventory_trades` (
  `trade_id` char(32) NOT NULL,
  `first_uuid` int NOT NULL,
  `second_uuid` int NOT NULL,
  `state` tinyint NOT NULL DEFAULT 0,
  `first_cash` int NOT NULL DEFAULT 0,
  `second_cash` int NOT NULL DEFAULT 0,
  PRIMARY KEY (`trade_id`),
  KEY `idx_inventory_trade_first` (`first_uuid`,`state`),
  KEY `idx_inventory_trade_second` (`second_uuid`,`state`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
