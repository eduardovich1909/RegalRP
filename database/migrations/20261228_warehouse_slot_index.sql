-- Non-unique index: old data can contain duplicate slots, reconciled by startup loader.
CREATE INDEX IF NOT EXISTS idx_warehouse_slots ON items_data (data_id, location, slotId);
