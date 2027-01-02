-- Do not infer identity from historical author names.
ALTER TABLE `questions` ADD COLUMN IF NOT EXISTS `AuthorUuid` INT NULL;
CREATE INDEX IF NOT EXISTS `questions_author_uuid` ON `questions` (`AuthorUuid`, `ID`);
