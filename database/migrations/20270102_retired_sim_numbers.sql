-- Required before deploying paid phone number changes.
CREATE TABLE IF NOT EXISTS `retired_sim_numbers` (
  `number` int(11) NOT NULL,
  `former_uuid` int(11) NOT NULL,
  `retired_at` datetime NOT NULL,
  PRIMARY KEY (`number`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
