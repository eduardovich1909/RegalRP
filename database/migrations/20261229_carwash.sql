CREATE TABLE IF NOT EXISTS carwash_receipts (
 operation CHAR(32) NOT NULL, buyer INT NOT NULL, login VARCHAR(50) NOT NULL, name VARCHAR(65) NOT NULL,
 biz_id INT NOT NULL, biz_bank_id INT NOT NULL, owner VARCHAR(256) NOT NULL, profit_bank_id INT NOT NULL,
 bank_before INT NOT NULL, bank_after INT NOT NULL, cash_before INT NOT NULL, cash_after INT NOT NULL,
 stock_before INT NOT NULL, stock_after INT NOT NULL, products_after MEDIUMTEXT NOT NULL, price INT NOT NULL, history_id INT NOT NULL,
 target INT NOT NULL, vehicle_id INT NOT NULL, org_id INT NOT NULL, org_slot INT NOT NULL, org_rank INT NOT NULL,
 key_num INT NOT NULL, vehicle_owner VARCHAR(256) NOT NULL, plate VARCHAR(32) NOT NULL, model VARCHAR(64) NOT NULL, native_key CHAR(32) NOT NULL,
 dirt_before FLOAT NOT NULL, db_dirt_before FLOAT NOT NULL, published TINYINT(1) NOT NULL DEFAULT 0, created DATETIME NOT NULL,
 PRIMARY KEY (operation), UNIQUE KEY uq_carwash_history (history_id), KEY idx_carwash_buyer (buyer,published), KEY idx_carwash_biz (biz_id,published), KEY idx_carwash_plate (plate,published)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
