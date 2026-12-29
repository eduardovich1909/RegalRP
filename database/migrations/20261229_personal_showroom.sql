CREATE TABLE IF NOT EXISTS `personal_showroom_receipts` (
 `operation` char(32) NOT NULL, `actor` int NOT NULL, `login` varchar(50) NOT NULL, `actor_name` varchar(50) NOT NULL,
 `route` tinyint NOT NULL, `price` int NOT NULL, `cash_before` int NOT NULL, `cash_after` int NOT NULL, `rb_before` int NOT NULL, `rb_after` int NOT NULL,
 `vehicle_id` int NOT NULL, `number` varchar(8) NOT NULL, `model` varchar(64) NOT NULL, `components` varchar(2048) NOT NULL, `aircraft` tinyint(1) NOT NULL,
 `key_id` int NOT NULL, `key_location` varchar(24) NOT NULL, `key_slot` int NOT NULL, `house_id` varchar(64) NULL, `garage_id` int NOT NULL, `garage_base` int NOT NULL, `garage_upgrade` int NOT NULL, `garage_slot` int NOT NULL, `garage_slots` varchar(1000) NULL,
 `created` datetime NOT NULL, `published` tinyint(1) NOT NULL DEFAULT 0,
 PRIMARY KEY (`operation`), KEY `ix_personal_showroom_actor` (`actor`,`published`), KEY `ix_personal_showroom_login` (`login`,`published`),
 CHECK (`actor`>0 AND `vehicle_id`>0 AND `key_id`>0 AND `key_slot`>=0 AND `key_location` IN ('inventory','warehouse') AND `price`>0 AND `cash_before`>=0 AND `cash_after`>=0 AND `rb_before`>=0 AND `rb_after`>=0 AND JSON_VALID(`components`) AND ((`route`=2 AND `cash_before`-`cash_after`=`price` AND `rb_before`=`rb_after`) OR (`route`=3 AND `rb_before`-`rb_after`=`price` AND `cash_before`=`cash_after`)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
