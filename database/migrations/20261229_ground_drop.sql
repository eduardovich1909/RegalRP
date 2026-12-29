CREATE TABLE IF NOT EXISTS ground_drops (
 id CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
 item_sql_id INT NOT NULL UNIQUE,
 creator INT NOT NULL,
 x DOUBLE NOT NULL,y DOUBLE NOT NULL,z DOUBLE NOT NULL,
 rx DOUBLE NOT NULL,ry DOUBLE NOT NULL,rz DOUBLE NOT NULL,
 dimension INT UNSIGNED NOT NULL,
 expires DATETIME NOT NULL,
 KEY ix_ground_expiry (expires)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS ground_drop_receipts (
 operation CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
 drop_id CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 actor INT NOT NULL,direction INT NOT NULL,item_sql_id INT NOT NULL,
 item_id SMALLINT NOT NULL,item_data VARCHAR(46) NOT NULL,
 amount INT NOT NULL,remaining INT NOT NULL,
 actor_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 published BOOLEAN NOT NULL DEFAULT FALSE,created DATETIME NOT NULL,
 KEY ix_ground_receipt_actor (actor,published),
 KEY ix_ground_receipt_drop (drop_id,published)
) ENGINE=InnoDB;
