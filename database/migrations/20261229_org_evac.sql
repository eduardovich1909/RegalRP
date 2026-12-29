CREATE TABLE IF NOT EXISTS org_evac_receipts (
 operation char(32) NOT NULL PRIMARY KEY, actor int NOT NULL,login varchar(50) NOT NULL,name varchar(50) NOT NULL,org_id int NOT NULL,owner_uuid int NOT NULL,member_rank int NOT NULL,joined datetime NOT NULL,
 plate varchar(25) NOT NULL,model varchar(50) NOT NULL,slot int NOT NULL,vehicle_rank int NOT NULL,price int NOT NULL,cash_before int NOT NULL,cash_after int NOT NULL,
 db_fuel_before int NOT NULL,fuel int NOT NULL,capacity int NOT NULL,db_dirt_before float NOT NULL,dirt float NOT NULL,health_before float NOT NULL,
 source_dimension int NOT NULL,source_x float NOT NULL,source_y float NOT NULL,source_z float NOT NULL,target_dimension int NOT NULL,target_x float NOT NULL,target_y float NOT NULL,target_z float NOT NULL,heading float NOT NULL,
 created datetime NOT NULL,published tinyint(1) NOT NULL DEFAULT 0,
 KEY ix_org_evac_actor(actor,published),KEY ix_org_evac_plate(plate,published),KEY ix_org_evac_org(org_id,published),
 CHECK(actor>0 AND org_id>0 AND owner_uuid>0 AND slot BETWEEN 0 AND 14 AND member_rank>=vehicle_rank AND vehicle_rank>=0 AND price=20 AND cash_after>=0 AND cash_before-cash_after=20 AND capacity BETWEEN 1 AND 500 AND fuel BETWEEN 0 AND capacity AND db_fuel_before BETWEEN 0 AND capacity AND dirt BETWEEN 0 AND 15 AND db_dirt_before BETWEEN 0 AND 15 AND source_dimension=0 AND target_dimension>0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
