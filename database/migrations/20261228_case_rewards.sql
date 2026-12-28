-- Durable, server-selected virtual case outcomes. No live migration executed.
CREATE TABLE IF NOT EXISTS `case_rewards` (
  `round_id` varchar(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `reward_index` int NOT NULL,
  `uuid` int NOT NULL,
  `payload` text NOT NULL,
  `sim` int NULL,
  `claimed` tinyint(1) NOT NULL DEFAULT 0,
  `created_at` datetime NOT NULL,
  PRIMARY KEY (`round_id`,`reward_index`),
  KEY `case_rewards_pending` (`uuid`,`claimed`),
  KEY `case_rewards_sim` (`sim`,`claimed`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
