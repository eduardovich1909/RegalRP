-- Partial capture only. Do not treat this table as full financial history.
CREATE TABLE IF NOT EXISTS regal_finance_events (
 actor INT NOT NULL,
 source VARCHAR(24) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 operation_key CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
 operation_id VARCHAR(150) NOT NULL,
 delta INT NOT NULL,
 occurred_utc DATETIME(6) NOT NULL,
 PRIMARY KEY (actor,source,operation_key),
 KEY idx_regal_finance_actor_time (actor,occurred_utc),
 CONSTRAINT chk_regal_finance_actor CHECK (actor>0),
 CONSTRAINT chk_regal_finance_delta CHECK (delta<>0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
