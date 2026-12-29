-- Apply only to an authorized stopped server or disposable test database.
CREATE TABLE IF NOT EXISTS `fraction_stock_money_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int(11) NOT NULL,
  `fraction_id` int(11) NOT NULL,
  `direction` int(11) NOT NULL CHECK (`direction` IN (1,2)),
  `amount` int(11) NOT NULL CHECK (`amount`>0),
  `stock_epoch` bigint NOT NULL,
  `cash_before` int(11) NOT NULL,
  `cash_after` int(11) NOT NULL,
  `earned_before` bigint unsigned NOT NULL,
  `db_earned_before` bigint unsigned NOT NULL,
  `earned_after` bigint unsigned NOT NULL,
  `treasury_persisted_before` int(11) NOT NULL,
  `treasury_before` int(11) NOT NULL,
  `treasury_after` int(11) NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_faction_cash_actor_pending` (`actor`,`published`),
  KEY `idx_faction_cash_fraction_pending` (`fraction_id`,`published`),
  CHECK (`actor`>0 AND `fraction_id` BETWEEN 1 AND 18 AND `stock_epoch`>=0 AND `cash_before`>=0 AND `cash_after`>=0 AND `db_earned_before`<=`earned_before`),
  CHECK ((`direction`=1 AND `treasury_before`>=`amount` AND `cash_after`-`cash_before`=`amount` AND `treasury_before`-`treasury_after`=`amount` AND `earned_after`>=`earned_before` AND CAST(`earned_after` AS DECIMAL(20,0))-CAST(`earned_before` AS DECIMAL(20,0))=`amount`) OR
         (`direction`=2 AND `cash_before`-`cash_after`=`amount` AND `treasury_after`-`treasury_before`=`amount` AND `earned_after`=`earned_before`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
