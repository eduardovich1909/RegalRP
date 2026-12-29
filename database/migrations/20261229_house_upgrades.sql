CREATE TABLE IF NOT EXISTS house_upgrade_receipts (
 operation char(32) NOT NULL PRIMARY KEY,actor int NOT NULL,login varchar(50) NOT NULL,owner varchar(50) NOT NULL,
 house_id int NOT NULL,house_type int NOT NULL,market_price int NOT NULL,bank_id int NOT NULL,garage_id int NOT NULL,action tinyint NOT NULL,
 healkit_before tinyint(1) NOT NULL,healkit_after tinyint(1) NOT NULL,alarm_before tinyint(1) NOT NULL,alarm_after tinyint(1) NOT NULL,
 price int NOT NULL,cash_before int NOT NULL,cash_after int NOT NULL,created datetime NOT NULL,published tinyint(1) NOT NULL DEFAULT 0,
 KEY ix_home_upgrade_actor(actor,published),KEY ix_home_upgrade_house(house_id,published),
 CHECK(actor>0 AND house_id>=0 AND house_type BETWEEN 1 AND 9 AND house_type<>7 AND bank_id>0 AND garage_id>=0 AND cash_after>=0 AND cash_before-cash_after=price AND ((action=1 AND price=2500 AND healkit_before=0 AND healkit_after=1 AND alarm_before=alarm_after) OR (action=2 AND price=3000 AND alarm_before=0 AND alarm_after=1 AND healkit_before=healkit_after)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
