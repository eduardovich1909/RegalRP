-- Additive/idempotent. Apply while stopped. Preserve all balances, old playtime,
-- monthly and VIP entitlements. Activation starts at the next 06:00 Moscow
-- (03:00 UTC) boundary; no retroactive backfill or duplicate cutover-day claim.
-- The legacy system continues only before this immutable activation date.
CREATE TABLE IF NOT EXISTS `daily_online_reward_config` (
  `id` tinyint NOT NULL PRIMARY KEY CHECK (`id`=1),
  `first_reward_day` char(10) CHARACTER SET ascii COLLATE ascii_bin NOT NULL
) ENGINE=InnoDB;
INSERT IGNORE INTO `daily_online_reward_config` (`id`,`first_reward_day`)
VALUES (1,DATE_FORMAT(DATE(UTC_TIMESTAMP()-INTERVAL 3 HOUR)+INTERVAL 1 DAY,'%Y-%m-%d'));
CREATE TABLE IF NOT EXISTS `daily_online_rewards` (
  `login` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
  `reward_day` char(10) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `active_ms` int NOT NULL DEFAULT 0 CHECK (`active_ms` BETWEEN 0 AND 10800000),
  `claimed` tinyint NOT NULL DEFAULT 0 CHECK (`claimed`=0 OR (`claimed`=1 AND `active_ms`>=7200000) OR (`claimed`=3 AND `active_ms`>=10800000)),
  PRIMARY KEY (`login`,`reward_day`)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS `daily_online_reward_receipts` (
  `token` char(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
  `login` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
  `reward_day` char(10) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `uuid` int NOT NULL,
  `active_ms` int NOT NULL CHECK (`active_ms` BETWEEN 0 AND 3600000),
  `credit` int NOT NULL CHECK (`credit` IN (0,150,250,400)),
  INDEX `daily_online_receipt_account_day` (`login`,`reward_day`)
) ENGINE=InnoDB;
