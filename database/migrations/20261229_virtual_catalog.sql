CREATE TABLE IF NOT EXISTS virtual_catalog_receipts (
 operation CHAR(32) NOT NULL, actor INT NOT NULL, login VARCHAR(50) NOT NULL, name VARCHAR(65) NOT NULL,
 biz_id INT NOT NULL, biz_bank_id INT NOT NULL, owner VARCHAR(256) NOT NULL, product VARCHAR(64) NOT NULL,
 profit_bank_id INT NOT NULL, bank_before INT NOT NULL, bank_after INT NOT NULL, cash_before INT NOT NULL, cash_after INT NOT NULL,
 stock_before INT NOT NULL, stock_after INT NOT NULL, price INT NOT NULL, products_after MEDIUMTEXT NOT NULL, history_id INT NOT NULL,
 item_id INT NOT NULL, item_count INT NOT NULL, item_data VARCHAR(46) NOT NULL, kind INT NOT NULL,
 scope_before CHAR(64) NOT NULL, scope_after CHAR(64) NOT NULL, changes MEDIUMTEXT NOT NULL,
 published TINYINT(1) NOT NULL DEFAULT 0, created DATETIME NOT NULL,
 PRIMARY KEY (operation), UNIQUE KEY uq_virtual_catalog_history (history_id), KEY idx_virtual_catalog_actor (actor,published), KEY idx_virtual_catalog_biz (biz_id,published)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
