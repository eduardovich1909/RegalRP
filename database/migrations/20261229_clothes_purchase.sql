CREATE TABLE IF NOT EXISTS clothes_purchase_receipts (
 operation CHAR(32) NOT NULL, actor INT NOT NULL, login VARCHAR(50) NOT NULL, name VARCHAR(65) NOT NULL, donate TINYINT(1) NOT NULL,
 biz_id INT NOT NULL, biz_type INT NOT NULL, biz_bank_id INT NOT NULL, owner VARCHAR(256) NOT NULL, product VARCHAR(50) NOT NULL,
 profit_bank_id INT NOT NULL, bank_before INT NOT NULL, bank_after INT NOT NULL, cash_before INT NOT NULL, cash_after INT NOT NULL,
 rb_before INT NOT NULL, rb_after INT NOT NULL, stock_before INT NOT NULL, stock_after INT NOT NULL, products_after MEDIUMTEXT NOT NULL,
 price INT NOT NULL, history_id INT NOT NULL, item_sql INT NOT NULL, item_id INT NOT NULL, item_data VARCHAR(46) NOT NULL,
 location VARCHAR(24) NOT NULL, slot INT NOT NULL, scope_before CHAR(64) NOT NULL, scope_after CHAR(64) NOT NULL,
 published TINYINT(1) NOT NULL DEFAULT 0, created DATETIME NOT NULL,
 PRIMARY KEY (operation), UNIQUE KEY uq_clothing_item (item_sql), KEY idx_clothing_actor (actor,published), KEY idx_clothing_login (login,published), KEY idx_clothing_biz (biz_id,published)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
