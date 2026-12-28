CREATE TABLE IF NOT EXISTS `property_sale_receipts` (
  `token` char(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `kind` tinyint NOT NULL,
  `asset_id` int NOT NULL,
  `seller_uuid` int NOT NULL,
  `buyer_uuid` int NOT NULL,
  `price` int NOT NULL,
  `created` datetime NOT NULL,
  PRIMARY KEY (`token`),
  KEY `idx_property_sale_asset` (`kind`,`asset_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
