-- Apply only to an authorized stopped server or a disposable test DB.
CREATE TABLE IF NOT EXISTS `paid_license_sales` (
  `operation` char(32) NOT NULL,
  `buyer` int(11) NOT NULL,
  `seller` int(11) NOT NULL,
  `issuer_fraction` int(11) NOT NULL,
  `category` int(11) NOT NULL CHECK (`category` IN (6,8)),
  `price` int(11) NOT NULL CHECK (`price`>0),
  `seller_fee` int(11) NOT NULL CHECK (`seller_fee`>=0),
  `city_credit` int(11) NOT NULL CHECK (`city_credit`>0),
  `buyer_before` int(11) NOT NULL,
  `buyer_after` int(11) NOT NULL,
  `seller_before` int(11) NOT NULL,
  `seller_after` int(11) NOT NULL,
  `city_before` int(11) NOT NULL,
  `city_after` int(11) NOT NULL,
  `created` datetime NOT NULL,
  PRIMARY KEY (`operation`),
  KEY `idx_paid_license_buyer` (`buyer`,`created`),
  KEY `idx_paid_license_seller` (`seller`,`created`),
  CHECK (`buyer`>0 AND `seller`>0 AND `buyer`<>`seller`),
  CHECK (`seller_fee`+`city_credit`=`price`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
