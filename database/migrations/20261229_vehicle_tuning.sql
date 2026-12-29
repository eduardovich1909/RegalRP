CREATE TABLE IF NOT EXISTS vehicle_tuning_receipts (
 operation char(32) NOT NULL PRIMARY KEY, actor int NOT NULL, login varchar(50) NOT NULL, name varchar(50) NOT NULL, mode tinyint NOT NULL,
 vehicle_id int NOT NULL, org_id int NOT NULL,key_num int NOT NULL,org_slot int NOT NULL,org_rank int NOT NULL, plate varchar(32) NOT NULL, model varchar(64) NOT NULL, holder varchar(50) NOT NULL,
 biz_id int NOT NULL,biz_bank int NOT NULL,history_id int NOT NULL,biz_owner varchar(50) NOT NULL,profit_bank int NOT NULL,profit_after int NOT NULL,products_after mediumtext NOT NULL,
 category varchar(32) NOT NULL,components_before mediumtext NOT NULL,components_after mediumtext NOT NULL,price int NOT NULL,cash_before int NOT NULL,cash_after int NOT NULL,
 created datetime NOT NULL,published tinyint(1) NOT NULL DEFAULT 0,
 KEY ix_tuning_actor(actor,published),KEY ix_tuning_asset(vehicle_id,published),KEY ix_tuning_org(org_id,published),KEY ix_tuning_plate(plate,published),KEY ix_tuning_biz(biz_id,published),
 CHECK(actor>0 AND mode BETWEEN 0 AND 2 AND price>0 AND cash_after>=0 AND cash_before-cash_after=price AND ((mode=1 AND org_id>0 AND vehicle_id=0) OR (mode<>1 AND vehicle_id>0 AND org_id=0)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
