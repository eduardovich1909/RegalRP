-- Historical A1 openings have no durable known remaining amount. They remain
-- zero; never reconstruct old loot from the initial receipt. New openings
-- explicitly set remaining=loot and revision=0 within their transaction.
ALTER TABLE public_safe_attempts
 ADD COLUMN IF NOT EXISTS remaining INT NOT NULL DEFAULT 0,
 ADD COLUMN IF NOT EXISTS revision BIGINT UNSIGNED NOT NULL DEFAULT 0;

CREATE TABLE IF NOT EXISTS public_safe_loot_receipts (
 operation CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
 opening CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 safe_id INT NOT NULL,actor INT NOT NULL,login VARCHAR(64) NOT NULL,name VARCHAR(64) NOT NULL,
 config_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 initial_loot INT NOT NULL,
 remaining_before INT NOT NULL,remaining_after INT NOT NULL,
 revision_before BIGINT UNSIGNED NOT NULL,revision_after BIGINT UNSIGNED NOT NULL,
 amount INT NOT NULL,bag_sql_id INT NOT NULL,bag_before INT NOT NULL,bag_after INT NOT NULL,
 moved_sql_id INT NOT NULL,moved_slot INT NOT NULL,
 scope_before CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 scope_after CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 published BOOLEAN NOT NULL DEFAULT FALSE,created DATETIME NOT NULL,
 KEY ix_public_loot_actor (actor,published),
 KEY ix_public_loot_safe (safe_id,published),
 KEY ix_public_loot_opening (opening),
 CHECK(safe_id>0 AND actor>0 AND initial_loot>0 AND amount>0 AND bag_sql_id>0
  AND remaining_before<=initial_loot AND remaining_after>=0 AND remaining_before-remaining_after=amount
  AND revision_after>revision_before AND CAST(revision_after AS DECIMAL(20,0))-CAST(revision_before AS DECIMAL(20,0))=1
  AND bag_before>=0 AND bag_after<=10000 AND bag_after-bag_before=amount
  AND ((moved_sql_id=0 AND moved_slot=-1) OR (moved_sql_id>0 AND moved_slot BETWEEN 0 AND 34)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
