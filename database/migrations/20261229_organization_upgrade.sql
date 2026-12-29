CREATE TABLE IF NOT EXISTS `organization_upgrade_receipts` (
 `operation` char(32) NOT NULL, `actor` int NOT NULL, `login` varchar(50) NOT NULL, `actor_name` varchar(50) NOT NULL,
 `org_id` int NOT NULL, `org_name` varchar(30) NOT NULL, `owner_uuid` int NOT NULL, `member_rank` int NOT NULL, `joined` datetime NOT NULL,
 `action` tinyint NOT NULL, `price` int NOT NULL, `office_before` tinyint NOT NULL, `office_after` tinyint NOT NULL, `stock_before` tinyint(1) NOT NULL, `stock_after` tinyint(1) NOT NULL, `open_stock` tinyint(1) NOT NULL,
 `cash_before` int NOT NULL, `cash_after` int NOT NULL, `rb_before` int NOT NULL, `rb_after` int NOT NULL,
 `created` datetime NOT NULL, `published` tinyint(1) NOT NULL DEFAULT 0,
 PRIMARY KEY (`operation`), KEY `ix_org_upgrade_actor` (`actor`,`published`), KEY `ix_org_upgrade_org` (`org_id`,`published`), KEY `ix_org_upgrade_login` (`login`,`published`),
 CHECK (`actor`>0 AND `org_id`>0 AND `owner_uuid`>0 AND `price`>=0 AND `cash_before`>=0 AND `cash_after`>=0 AND `rb_before`>=0 AND `rb_after`>=0 AND `office_before` BETWEEN 0 AND 2 AND `office_after` BETWEEN 0 AND 2 AND ((`action`=1 AND `stock_before`=0 AND `stock_after`=1 AND `office_before`=`office_after` AND `cash_before`-`cash_after`=`price` AND `rb_before`=`rb_after`) OR (`action`=2 AND `office_before`=0 AND `office_after`=1 AND `stock_before`=`stock_after` AND `cash_before`-`cash_after`=`price` AND `rb_before`=`rb_after`) OR (`action`=3 AND `office_before`=1 AND `office_after`=2 AND `stock_before`=`stock_after` AND `rb_before`-`rb_after`=`price` AND `cash_before`=`cash_after`)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
