-- Apply only to an authorized, stopped server or a disposable test DB.
-- Existing levels and experience are untouched; unearned legacy time is not backfilled.
ALTER TABLE `characters` ADD COLUMN IF NOT EXISTS `passive_xp_ms` int(11) NOT NULL DEFAULT 0
    CHECK (`passive_xp_ms` >= 0 AND `passive_xp_ms` < 3600000) AFTER `exp`,
    ADD COLUMN IF NOT EXISTS `passive_xp_revision` bigint(20) unsigned NOT NULL DEFAULT 0 AFTER `passive_xp_ms`;
