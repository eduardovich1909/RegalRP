CREATE TABLE IF NOT EXISTS `referral_rewards` (
  `source_login` varchar(50) NOT NULL,
  `owner_login` varchar(50) NOT NULL,
  `owner_uuid` int NOT NULL,
  `cash` int NOT NULL,
  `rb` int NOT NULL,
  `vip_rank` int NOT NULL,
  `vip_days` int NOT NULL,
  `free_case` tinyint(1) NOT NULL,
  `settled` tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY (`source_login`),
  KEY `idx_referral_pending` (`owner_uuid`,`settled`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
