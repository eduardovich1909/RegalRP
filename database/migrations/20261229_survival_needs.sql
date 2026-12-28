-- Apply only to an authorized, stopped server or a disposable test DB.
-- Existing HP is unchanged; existing characters start with full needs, no offline debt.
ALTER TABLE `characters`
 ADD COLUMN IF NOT EXISTS `survival_hunger` int(11) NOT NULL DEFAULT 100 CHECK (`survival_hunger` >= 0 AND `survival_hunger` <= 100),
 ADD COLUMN IF NOT EXISTS `survival_thirst` int(11) NOT NULL DEFAULT 100 CHECK (`survival_thirst` >= 0 AND `survival_thirst` <= 100),
 ADD COLUMN IF NOT EXISTS `survival_ms` int(11) NOT NULL DEFAULT 0 CHECK (`survival_ms` >= 0 AND `survival_ms` < 900000),
 ADD COLUMN IF NOT EXISTS `survival_revision` bigint(20) unsigned NOT NULL DEFAULT 0;
-- Also upgrade an earlier disposable draft that restricted this phase to one minute.
-- MODIFY preserves every existing phase value; it never resets accrued elapsed time.
ALTER TABLE `characters`
 MODIFY COLUMN `survival_ms` int(11) NOT NULL DEFAULT 0 CHECK (`survival_ms` >= 0 AND `survival_ms` < 900000);
