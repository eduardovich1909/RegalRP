CREATE TABLE IF NOT EXISTS garage_upgrade_receipts (
 operation char(32) NOT NULL PRIMARY KEY,actor int NOT NULL,login varchar(50) NOT NULL,owner varchar(50) NOT NULL,house_id int NOT NULL,house_type int NOT NULL,market_price int NOT NULL,bank_id int NOT NULL,garage_id int NOT NULL,
 healkit tinyint(1) NOT NULL,alarm tinyint(1) NOT NULL,base_type int NOT NULL,upgrade_before int NOT NULL,grade_after int NOT NULL,donate tinyint(1) NOT NULL,price int NOT NULL,
 cash_before int NOT NULL,cash_after int NOT NULL,rb_before int NOT NULL,rb_after int NOT NULL,slots_before mediumtext NOT NULL,slots_after mediumtext NOT NULL,rooms mediumtext NOT NULL,car_proof mediumtext NOT NULL,created datetime NOT NULL,published tinyint(1) NOT NULL DEFAULT 0,
 KEY ix_garage_upgrade_actor(actor,published),KEY ix_garage_upgrade_house(house_id,published),KEY ix_garage_upgrade_garage(garage_id,published),
 CHECK(actor>0 AND house_id>=0 AND garage_id>0 AND grade_after IN (0,1,2,3,4,5,7,8,9) AND price>=0 AND cash_after>=0 AND rb_after>=0 AND ((donate=0 AND grade_after<=5 AND cash_before-cash_after=price AND rb_before=rb_after) OR (donate=1 AND grade_after>=7 AND rb_before-rb_after=price AND cash_before=cash_after)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
