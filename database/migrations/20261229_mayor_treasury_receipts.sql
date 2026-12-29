-- Apply only to an authorized stopped server or disposable test database.
CREATE TABLE IF NOT EXISTS `mayor_treasury_receipts` (
  `operation` char(32) NOT NULL,
  `actor` int(11) NOT NULL,
  `holder` varchar(65) NOT NULL,
  `bank_id` int(11) NOT NULL,
  `direction` int(11) NOT NULL CHECK (`direction` IN (1,2)),
  `amount` int(11) NOT NULL CHECK (`amount`>0),
  `take_limit` int(11) NOT NULL,
  `bank_before` int(11) NOT NULL,
  `bank_after` int(11) NOT NULL,
  `city_persisted_before` int(11) NOT NULL,
  `city_before` int(11) NOT NULL,
  `city_after` int(11) NOT NULL,
  `published` tinyint(1) NOT NULL DEFAULT 0,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_mayor_treasury_pending` (`published`),
  CHECK (`actor`>0 AND `bank_id`>0 AND `bank_before`>=0 AND `bank_after`>=0),
  CHECK ((`direction`=1 AND `amount`<=`take_limit` AND `city_before`>=`amount` AND `bank_after`-`bank_before`=`amount` AND `city_before`-`city_after`=`amount`) OR
         (`direction`=2 AND `bank_before`-`bank_after`=`amount` AND `city_after`-`city_before`=`amount`))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
