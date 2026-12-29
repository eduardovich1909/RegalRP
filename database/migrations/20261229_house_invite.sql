CREATE TABLE IF NOT EXISTS house_invite_receipts (
 operation CHAR(32) NOT NULL, owner_id INT NOT NULL, guest_id INT NOT NULL,
 owner_login VARCHAR(50) NOT NULL, guest_login VARCHAR(50) NOT NULL,
 owner_name VARCHAR(50) NOT NULL, guest_name VARCHAR(50) NOT NULL,
 house_id INT NOT NULL, garage_id INT NOT NULL, house_type INT NOT NULL, admin_level INT NOT NULL, epoch BIGINT NOT NULL,
 before_rooms MEDIUMTEXT NOT NULL, after_rooms MEDIUMTEXT NOT NULL,
 published TINYINT(1) NOT NULL DEFAULT 0, created DATETIME NOT NULL,
 PRIMARY KEY (operation), KEY idx_house_invite_owner (owner_id,published), KEY idx_house_invite_guest (guest_id,published), KEY idx_house_invite_house (house_id,published)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
