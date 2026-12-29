CREATE TABLE IF NOT EXISTS furniture_craft_receipts (
 operation char(32) NOT NULL PRIMARY KEY,actor int NOT NULL,login varchar(50) NOT NULL,owner varchar(50) NOT NULL,
 house_id int NOT NULL,house_type int NOT NULL,market_price int NOT NULL,bank_id int NOT NULL,garage_id int NOT NULL,healkit tinyint(1) NOT NULL,alarm tinyint(1) NOT NULL,
 item_id int NOT NULL,name varchar(128) NOT NULL,model varchar(128) NOT NULL,storage tinyint(1) NOT NULL,catalog_price int NOT NULL,cash int NOT NULL,db_earned bigint unsigned NOT NULL,
 recipe text NOT NULL,scope_before char(64) NOT NULL,scope_after char(64) NOT NULL,changes mediumtext NOT NULL,furniture_before mediumtext NOT NULL,furniture_after mediumtext NOT NULL,
 created datetime NOT NULL,published tinyint(1) NOT NULL DEFAULT 0,
 KEY ix_furniture_craft_actor(actor,published),KEY ix_furniture_craft_house(house_id,published),
 CHECK(actor>0 AND house_id>=0 AND item_id>=0 AND catalog_price>=0 AND cash>=0 AND scope_before<>scope_after)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
