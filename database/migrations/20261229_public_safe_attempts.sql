CREATE TABLE IF NOT EXISTS public_safe_attempts (
 operation CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
 safe_id INT NOT NULL,actor INT NOT NULL,login VARCHAR(64) NOT NULL,name VARCHAR(64) NOT NULL,fraction_id INT NOT NULL,
 config_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 source_sql_id INT NOT NULL,source_before INT NOT NULL,source_after INT NOT NULL,source_data VARCHAR(46) NULL,
 opened BOOLEAN NOT NULL,loot INT NOT NULL,open_until DATETIME NOT NULL,closed BOOLEAN NOT NULL,
 scope_before CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 scope_after CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 published BOOLEAN NOT NULL DEFAULT FALSE,created DATETIME NOT NULL,
 KEY ix_public_safe_actor (actor,published),
 KEY ix_public_safe_active (safe_id,opened,closed,published),
 CHECK(safe_id>0 AND actor>0 AND fraction_id IN (1,2,3,4,5,16) AND source_sql_id>0 AND source_before BETWEEN 1 AND 10 AND source_after=source_before-1
   AND ((opened=1 AND loot>0 AND open_until>created) OR (opened=0 AND loot=0 AND closed=1)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
