CREATE TABLE IF NOT EXISTS `system_payouts` (
    `source` varchar(150) NOT NULL,
    `uuid` int NOT NULL,
    `amount` int NOT NULL,
    `prefer_bank` tinyint(1) NOT NULL DEFAULT 0,
    `detail` varchar(120) NOT NULL DEFAULT '',
    `settled` tinyint(1) NOT NULL DEFAULT 0,
    `paid_bank` int NOT NULL DEFAULT 0,
    `created` datetime NOT NULL,
    `settled_at` datetime NULL,
    PRIMARY KEY (`source`),
    KEY `idx_system_payout_pending` (`settled`,`source`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
-- The legacy lottery schema has no initial row on a fresh install.
INSERT INTO `lottery` (`number`) SELECT 1 WHERE NOT EXISTS (SELECT 1 FROM `lottery`) AND NOT EXISTS (SELECT 1 FROM `lottery_players`);
CREATE INDEX IF NOT EXISTS idx_lottery_round_ticket ON lottery_players (number,ticket);
