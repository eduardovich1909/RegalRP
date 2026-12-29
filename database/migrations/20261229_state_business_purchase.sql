CREATE TABLE IF NOT EXISTS `state_business_purchase_receipts` (
 `operation` char(32) NOT NULL, `actor` int NOT NULL, `login` varchar(50) NOT NULL, `actor_name` varchar(50) NOT NULL, `vip` tinyint NOT NULL, `admin_level` int NOT NULL, `server_number` int NOT NULL,
 `business_id` int NOT NULL, `business_type` int NOT NULL, `price` int NOT NULL, `cash_before` int NOT NULL, `cash_after` int NOT NULL,
 `bank_id` int NOT NULL, `bank_holder` varchar(256) NOT NULL, `reserve_before` int NOT NULL, `reserve_after` int NOT NULL, `tax_rate` double NOT NULL, `mafia` int NOT NULL,
 `products_before` text NOT NULL, `products_after` text NOT NULL, `orders_before` text NOT NULL, `orders_after` text NOT NULL, `taken_indices` text NOT NULL, `owned_before` varchar(50) NOT NULL, `owned_after` varchar(50) NOT NULL,
 `created` datetime NOT NULL, `published` tinyint(1) NOT NULL DEFAULT 0,
 PRIMARY KEY (`operation`), KEY `ix_state_biz_actor` (`actor`,`published`), KEY `ix_state_biz_asset` (`business_id`,`published`),
 CHECK (`actor`>0 AND `vip` BETWEEN 0 AND 5 AND `admin_level`>=0 AND `server_number`>=0 AND (`server_number`=0 OR `admin_level` NOT BETWEEN 1 AND 6) AND `business_id`>=0 AND `price`>=0 AND `cash_before`>=0 AND `cash_after`>=0 AND `cash_before`-`cash_after`=`price` AND `bank_id`>0 AND `reserve_before`>=0 AND `reserve_after`>=0 AND `tax_rate`>=0 AND JSON_VALID(`products_before`) AND JSON_VALID(`products_after`) AND JSON_VALID(`orders_before`) AND JSON_VALID(`orders_after`) AND JSON_VALID(`taken_indices`) AND JSON_VALID(`owned_before`) AND JSON_VALID(`owned_after`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
