-- Read-only. Must agree with FinanceLedgerStore.ConfigureCapture.
-- Returns exactly 1 for the supported schema; 0 for missing/incompatible schema.
SELECT CASE WHEN
 (SELECT COUNT(*) FROM information_schema.TABLES
  WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND ENGINE='InnoDB')=1
 AND (SELECT COUNT(*) FROM information_schema.COLUMNS
      WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events')=6
 AND (SELECT COUNT(*) FROM information_schema.COLUMNS
      WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND IS_NULLABLE='NO' AND (
        (COLUMN_NAME IN ('actor','delta') AND DATA_TYPE='int' AND COLUMN_TYPE NOT LIKE '%unsigned%') OR
        (COLUMN_NAME='source' AND DATA_TYPE='varchar' AND CHARACTER_MAXIMUM_LENGTH=24 AND COLLATION_NAME='ascii_bin') OR
        (COLUMN_NAME='operation_key' AND DATA_TYPE='char' AND CHARACTER_MAXIMUM_LENGTH=64 AND COLLATION_NAME='ascii_bin') OR
        (COLUMN_NAME='operation_id' AND DATA_TYPE='varchar' AND CHARACTER_MAXIMUM_LENGTH=150 AND COLLATION_NAME='utf8mb4_bin') OR
        (COLUMN_NAME='occurred_utc' AND DATA_TYPE='datetime' AND DATETIME_PRECISION=6)
      ))=6
 AND (SELECT COUNT(*) FROM information_schema.STATISTICS
      WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND INDEX_NAME='PRIMARY')=3
 AND (SELECT COUNT(*) FROM information_schema.STATISTICS
      WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND INDEX_NAME='PRIMARY'
        AND NON_UNIQUE=0 AND SUB_PART IS NULL AND (
          (SEQ_IN_INDEX=1 AND COLUMN_NAME='actor') OR
          (SEQ_IN_INDEX=2 AND COLUMN_NAME='source') OR
          (SEQ_IN_INDEX=3 AND COLUMN_NAME='operation_key')
        ))=3
 AND (SELECT COUNT(*) FROM information_schema.STATISTICS
      WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'
        AND INDEX_NAME='idx_regal_finance_actor_time')=2
 AND (SELECT COUNT(*) FROM information_schema.STATISTICS
      WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'
        AND INDEX_NAME='idx_regal_finance_actor_time' AND NON_UNIQUE=1 AND SUB_PART IS NULL AND INDEX_TYPE='BTREE' AND (
          (SEQ_IN_INDEX=1 AND COLUMN_NAME='actor') OR
          (SEQ_IN_INDEX=2 AND COLUMN_NAME='occurred_utc')
        ))=2
 THEN 1 ELSE 0 END AS finance_schema_ready;
