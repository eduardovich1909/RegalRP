CREATE TABLE IF NOT EXISTS `organization_option_receipts` (
 `operation` char(32) NOT NULL, `actor` int NOT NULL, `login` varchar(50) NOT NULL, `actor_name` varchar(50) NOT NULL,
 `org_id` int NOT NULL, `org_name` varchar(30) NOT NULL, `owner_uuid` int NOT NULL, `member_rank` int NOT NULL, `joined` datetime NOT NULL,
 `action` tinyint NOT NULL, `flag_index` int NOT NULL, `price` int NOT NULL, `office` tinyint NOT NULL, `stock` tinyint(1) NOT NULL, `open_stock` tinyint(1) NOT NULL,
 `crime_before` tinyint(1) NOT NULL, `crime_after` tinyint(1) NOT NULL, `mask_before` int NOT NULL, `mask_after` int NOT NULL,
 `cash_before` int NOT NULL, `cash_after` int NOT NULL, `rb_before` int NOT NULL, `rb_after` int NOT NULL,
 `created` datetime NOT NULL, `published` tinyint(1) NOT NULL DEFAULT 0,
 PRIMARY KEY (`operation`), KEY `ix_org_option_actor` (`actor`,`published`), KEY `ix_org_option_org` (`org_id`,`published`), KEY `ix_org_option_login` (`login`,`published`),
 CHECK (`actor`>0 AND `org_id`>0 AND `owner_uuid`>0 AND `price`>=0 AND `office` BETWEEN 0 AND 2 AND `mask_before` BETWEEN 0 AND 32767 AND `mask_after` BETWEEN 0 AND 32767 AND `cash_before`>=0 AND `cash_after`>=0 AND `rb_before`>=0 AND `rb_after`>=0 AND ((`action`=1 AND `actor`=`owner_uuid` AND `flag_index`=-1 AND `crime_before`<>`crime_after` AND `mask_before`=`mask_after` AND `rb_before`-`rb_after`=`price` AND `cash_before`=`cash_after`) OR (`action`=2 AND `flag_index` BETWEEN 0 AND 14 AND `crime_before`=1 AND `crime_after`=1 AND (`mask_before` & (1 << `flag_index`))=0 AND `mask_after`=(`mask_before` | (1 << `flag_index`)) AND `cash_before`-`cash_after`=`price` AND `rb_before`=`rb_after`)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
