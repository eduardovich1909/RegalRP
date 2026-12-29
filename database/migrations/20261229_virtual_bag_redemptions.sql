CREATE TABLE IF NOT EXISTS virtual_bag_redemptions (
 operation CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
 actor INT NOT NULL,
 login VARCHAR(64) NOT NULL,
 name VARCHAR(64) NOT NULL,
 item_sql_id INT NOT NULL UNIQUE,
 item_data VARCHAR(46) NOT NULL,
 value INT NOT NULL,payout INT NOT NULL,
 cash_before INT NOT NULL,cash_after INT NOT NULL,
 earned_before BIGINT UNSIGNED NOT NULL,db_earned_before BIGINT UNSIGNED NOT NULL,earned_after BIGINT UNSIGNED NOT NULL,
 scope_before CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 scope_after CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 published BOOLEAN NOT NULL DEFAULT FALSE,created DATETIME NOT NULL,
 KEY ix_virtual_bag_actor (actor,published),
 CHECK (actor>0 AND item_sql_id>0 AND value BETWEEN 1 AND 10000 AND payout=FLOOR(value*97/100)
        AND cash_before>=0 AND cash_after>=0 AND cash_after-cash_before=payout
        AND db_earned_before<=earned_before AND earned_after>=earned_before
        AND CAST(earned_after AS DECIMAL(20,0))-CAST(earned_before AS DECIMAL(20,0))=payout)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
