-- Add before deploying the server-owned Sapper protocol. No old CEF state is trusted.
CREATE TABLE IF NOT EXISTS `sapper_rounds` (
    `login` varchar(50) NOT NULL,
    `round_id` char(32) NOT NULL,
    `stake` int NOT NULL,
    `mines` char(7) NOT NULL,
    `progress` int NOT NULL DEFAULT 0,
    `settled` tinyint(1) NOT NULL DEFAULT 0,
    `lost_row` int NOT NULL DEFAULT -1,
    `payout` int NOT NULL DEFAULT 0,
    PRIMARY KEY (`login`),
    UNIQUE KEY `uk_sapper_round` (`round_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
