-- Apply only to an authorized stopped server or disposable test database.
CREATE TABLE IF NOT EXISTS `organization_cash_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int(11) NOT NULL,
  `org_id` int(11) NOT NULL,
  `owner_uuid` int(11) NOT NULL,
  `actor_login` varchar(50) NOT NULL,
  `actor_name` varchar(100) NOT NULL,
  `office_upgrade` int(11) NOT NULL,
  `direction` int(11) NOT NULL CHECK (`direction` IN (1,2)),
  `amount` int(11) NOT NULL CHECK (`amount`>0),
  `stock_epoch` bigint NOT NULL,
  `cash_before` int(11) NOT NULL,
  `cash_after` int(11) NOT NULL,
  `earned_before` bigint unsigned NOT NULL,
  `db_earned_before` bigint unsigned NOT NULL,
  `earned_after` bigint unsigned NOT NULL,
  `money_persisted_before` int(11) NOT NULL,
  `money_before` int(11) NOT NULL,
  `money_after` int(11) NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_faction_cash_actor_pending` (`actor`,`published`),
  KEY `idx_faction_cash_org_pending` (`org_id`,`published`),
  CHECK (`owner_uuid`>0 AND `office_upgrade` BETWEEN 0 AND 2 AND `actor`>0 AND `org_id`>0 AND `stock_epoch`>=0 AND `cash_before`>=0 AND `cash_after`>=0 AND `db_earned_before`<=`earned_before`),
  CHECK ((`direction`=1 AND `money_before`>=`amount` AND `cash_after`-`cash_before`=`amount` AND `money_before`-`money_after`=`amount` AND `earned_after`>=`earned_before` AND CAST(`earned_after` AS DECIMAL(20,0))-CAST(`earned_before` AS DECIMAL(20,0))=`amount`) OR
         (`direction`=2 AND `cash_before`-`cash_after`=`amount` AND `money_after`-`money_before`=`amount` AND `earned_after`=`earned_before`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
