-- Existing installations only. Run against the authorized REGAL logs schema
-- after all old game resources have been stopped and the parameterized logger
-- has been deployed/verified. No log records are deleted.
DROP PROCEDURE IF EXISTS `addLogsData`;
DROP PROCEDURE IF EXISTS `updLogsData`;
