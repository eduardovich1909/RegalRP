-- Existing email/GA values do NOT certify address ownership.
-- Apply before deploying code that reads email_verified. Back up the DB first.
ALTER TABLE accounts
    ADD COLUMN IF NOT EXISTS email_verified TINYINT(1) NOT NULL DEFAULT 0 AFTER email,
    ADD COLUMN IF NOT EXISTS verified_email_key VARCHAR(100) COLLATE utf8mb4_general_ci
        GENERATED ALWAYS AS (IF(email_verified = 1, LOWER(email), NULL)) STORED,
    ADD UNIQUE INDEX IF NOT EXISTS uk_accounts_verified_email (verified_email_key);
