CREATE TABLE IF NOT EXISTS furniture_trade_receipts (
 operation char(32) NOT NULL PRIMARY KEY, actor int NOT NULL,login varchar(50) NOT NULL,owner varchar(50) NOT NULL,
 house_id int NOT NULL,house_type int NOT NULL,market_price int NOT NULL,bank_id int NOT NULL,garage_id int NOT NULL,healkit tinyint(1) NOT NULL,alarm tinyint(1) NOT NULL,
 mode tinyint NOT NULL,item_id int NOT NULL,name varchar(128) NOT NULL,model varchar(128) NOT NULL,storage tinyint(1) NOT NULL,price int NOT NULL,catalog_price int NOT NULL,
 cash_before int NOT NULL,cash_after int NOT NULL,earned_before bigint unsigned NOT NULL,db_earned_before bigint unsigned NOT NULL,earned_after bigint unsigned NOT NULL,
 furniture_before mediumtext NOT NULL,furniture_after mediumtext NOT NULL,created datetime NOT NULL,published tinyint(1) NOT NULL DEFAULT 0,
 KEY ix_furniture_actor(actor,published),KEY ix_furniture_house(house_id,published),
 CHECK(actor>0 AND house_id>=0 AND item_id>=0 AND price>=0 AND catalog_price>=0 AND cash_after>=0 AND db_earned_before<=earned_before AND ((mode=0 AND price=catalog_price AND cash_before-cash_after=price AND earned_after=earned_before) OR (mode=2 AND cash_after-cash_before=price AND earned_after-earned_before=price)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
