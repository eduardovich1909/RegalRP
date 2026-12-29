CREATE TABLE IF NOT EXISTS impound_receipts (
 operation CHAR(32) NOT NULL, actor INT NOT NULL, login VARCHAR(50) NOT NULL, name VARCHAR(65) NOT NULL,
 ticket_id INT NOT NULL, type INT NOT NULL, vehicle_id INT NOT NULL, org_id INT NOT NULL,
 plate VARCHAR(15) NOT NULL, model VARCHAR(64) NOT NULL, holder VARCHAR(256) NOT NULL, asset_key INT NOT NULL,
 slot INT NOT NULL, garage_id INT NOT NULL, house_id INT NOT NULL, dimension INT NOT NULL, destination INT NOT NULL,
 price INT NOT NULL, cash_before INT NOT NULL, cash_after INT NOT NULL, fuel INT NOT NULL, health INT NOT NULL, dirt FLOAT NOT NULL,
 position VARCHAR(80) NOT NULL, rotation VARCHAR(80) NOT NULL, published TINYINT(1) NOT NULL DEFAULT 0, created DATETIME NOT NULL,
 PRIMARY KEY (operation), UNIQUE KEY uq_impound_ticket (ticket_id), KEY idx_impound_actor (actor,published), KEY idx_impound_plate (plate,published)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
