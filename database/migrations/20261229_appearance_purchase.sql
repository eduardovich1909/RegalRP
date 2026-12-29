CREATE TABLE IF NOT EXISTS appearance_purchase_receipts (
 operation CHAR(32) NOT NULL, actor INT NOT NULL, login VARCHAR(50) NOT NULL, name VARCHAR(65) NOT NULL,
 biz_id INT NOT NULL, biz_type INT NOT NULL, biz_bank_id INT NOT NULL, owner VARCHAR(256) NOT NULL,
 profit_bank_id INT NOT NULL, bank_before INT NOT NULL, bank_after INT NOT NULL, cash_before INT NOT NULL, cash_after INT NOT NULL,
 stock_before INT NOT NULL, stock_after INT NOT NULL, price INT NOT NULL, products_after MEDIUMTEXT NOT NULL, history_id INT NOT NULL,
 kind INT NOT NULL, before_json MEDIUMTEXT NOT NULL, after_json MEDIUMTEXT NOT NULL,
 published TINYINT(1) NOT NULL DEFAULT 0, created DATETIME NOT NULL,
 PRIMARY KEY (operation), UNIQUE KEY uq_appearance_history (history_id), KEY idx_appearance_actor (actor,published), KEY idx_appearance_biz (biz_id,published)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
