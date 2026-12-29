-- Existing ordinary character/expiry receipts have no backpack scope.
ALTER TABLE ground_drop_receipts
 ADD COLUMN IF NOT EXISTS backpack_bag_id INT NOT NULL DEFAULT 0,
 ADD COLUMN IF NOT EXISTS backpack_owner VARCHAR(32) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NULL,
 ADD COLUMN IF NOT EXISTS backpack_capacity INT NOT NULL DEFAULT 0,
 ADD COLUMN IF NOT EXISTS backpack_before_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NULL,
 ADD COLUMN IF NOT EXISTS backpack_after_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NULL;
CREATE INDEX IF NOT EXISTS ix_ground_receipt_backpack ON ground_drop_receipts(backpack_bag_id,published);
