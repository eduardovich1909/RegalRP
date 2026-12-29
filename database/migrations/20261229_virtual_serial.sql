ALTER TABLE virtual_catalog_receipts
 ADD COLUMN IF NOT EXISTS serial INT NULL,
 ADD COLUMN IF NOT EXISTS serial_before INT NOT NULL DEFAULT 0,
 ADD COLUMN IF NOT EXISTS serial_after INT NOT NULL DEFAULT 0,
 ADD COLUMN IF NOT EXISTS serial_exists TINYINT(1) NOT NULL DEFAULT 0,
 ADD UNIQUE KEY IF NOT EXISTS uq_virtual_serial (serial);
CREATE INDEX IF NOT EXISTS idx_virtual_item_data ON items_data(item_data);
