CREATE TABLE IF NOT EXISTS `purchase_identifier_locks` (
  `kind` varchar(16) NOT NULL,
  `value` varchar(46) NOT NULL,
  PRIMARY KEY (`kind`,`value`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
