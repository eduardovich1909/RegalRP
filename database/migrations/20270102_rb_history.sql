-- Additive, online writer unchanged. Install while stopped; no historical rows inferred.
-- The foreign key binds history to existing account lifetime (deleted login cannot leak to reuse).
CREATE TABLE IF NOT EXISTS regal_rb_history (
  id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
  login VARCHAR(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
  before_rb INT NOT NULL,
  after_rb INT NOT NULL,
  delta BIGINT NOT NULL,
  direction TINYINT NOT NULL,
  reason VARCHAR(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
  occurred_utc DATETIME(6) NOT NULL,
  CONSTRAINT fk_regal_rb_history_account FOREIGN KEY (login) REFERENCES accounts(login) ON DELETE CASCADE ON UPDATE CASCADE,
  CONSTRAINT chk_regal_rb_history_delta CHECK (delta = CAST(after_rb AS SIGNED)-CAST(before_rb AS SIGNED) AND delta<>0 AND direction=SIGN(delta)),
  KEY idx_regal_rb_history_account_direction_time (login,direction,occurred_utc,id),
  KEY idx_regal_rb_history_account_id (login,id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
-- Single-statement triggers execute in the same InnoDB transaction as the balance.
-- No session variables, no-op/replayed assignments do not create rows.
CREATE TRIGGER IF NOT EXISTS regal_rb_history_update AFTER UPDATE ON accounts FOR EACH ROW
  INSERT INTO regal_rb_history(login,before_rb,after_rb,delta,direction,reason,occurred_utc)
  SELECT NEW.login,OLD.redbucks,NEW.redbucks,CAST(NEW.redbucks AS SIGNED)-CAST(OLD.redbucks AS SIGNED),
    SIGN(CAST(NEW.redbucks AS SIGNED)-CAST(OLD.redbucks AS SIGNED)), 'Изменение баланса',UTC_TIMESTAMP(6)
  WHERE NEW.redbucks<>OLD.redbucks;
CREATE TRIGGER IF NOT EXISTS regal_rb_history_insert AFTER INSERT ON accounts FOR EACH ROW
  INSERT INTO regal_rb_history(login,before_rb,after_rb,delta,direction,reason,occurred_utc)
  SELECT NEW.login,0,NEW.redbucks,NEW.redbucks,SIGN(NEW.redbucks),'Начальный баланс',UTC_TIMESTAMP(6)
  WHERE NEW.redbucks<>0;
