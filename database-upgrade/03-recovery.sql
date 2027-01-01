-- MySQL 8. Run on a restored copy after 01-check.sql and 02-unique-keys.sql.
-- Stop every writer. Run each statement in this connection. DDL commits separately.
-- Existing category rows start at revision 1 with no cleanup pending.
SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Category' AND COLUMN_NAME = 'Revision'
), 'SELECT 1', 'ALTER TABLE Category ADD COLUMN Revision INT NOT NULL DEFAULT 1');
PREPARE recovery FROM @ddl;
EXECUTE recovery;
DEALLOCATE PREPARE recovery;

SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Category' AND COLUMN_NAME = 'PendingAction'
), 'SELECT 1', 'ALTER TABLE Category ADD COLUMN PendingAction TEXT NULL');
PREPARE recovery FROM @ddl;
EXECUTE recovery;
DEALLOCATE PREPARE recovery;

CREATE TABLE IF NOT EXISTS GuildDeparture (
    GuildId BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    RecordedTicks BIGINT NOT NULL
) ENGINE=InnoDB;

-- Resolve duplicate IDs manually before adding any missing unique keys.

SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Category' AND NON_UNIQUE = 0
    GROUP BY INDEX_NAME
    HAVING COUNT(*) = 1 AND COUNT(SUB_PART) = 0
       AND GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX) IN ('CategoryId')
), 'SELECT 1', 'ALTER TABLE Category ADD UNIQUE KEY UX_Category_CategoryId (CategoryId)');
PREPARE recovery FROM @ddl;
EXECUTE recovery;
DEALLOCATE PREPARE recovery;

SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Category' AND NON_UNIQUE = 0
    GROUP BY INDEX_NAME
    HAVING COUNT(*) = 1 AND COUNT(SUB_PART) = 0
       AND GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX) IN ('RoleId')
), 'SELECT 1', 'ALTER TABLE Category ADD UNIQUE KEY UX_Category_RoleId (RoleId)');
PREPARE recovery FROM @ddl;
EXECUTE recovery;
DEALLOCATE PREPARE recovery;

SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'SteamLink' AND NON_UNIQUE = 0
    GROUP BY INDEX_NAME
    HAVING COUNT(*) = 2 AND COUNT(SUB_PART) = 0
       AND GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX) IN ('GuildId,UserId', 'UserId,GuildId')
), 'SELECT 1', 'ALTER TABLE SteamLink ADD UNIQUE KEY UX_SteamLink_Guild_User (GuildId,UserId)');
PREPARE recovery FROM @ddl;
EXECUTE recovery;
DEALLOCATE PREPARE recovery;

SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'QuoteMessage' AND NON_UNIQUE = 1
    GROUP BY INDEX_NAME
    HAVING COUNT(*) = 2 AND COUNT(SUB_PART) = 0
       AND GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX) IN ('GuildId,ChannelId')
), 'SELECT 1', 'ALTER TABLE QuoteMessage ADD KEY IX_QuoteMessage_Guild_Channel (GuildId,ChannelId)');
PREPARE recovery FROM @ddl;
EXECUTE recovery;
DEALLOCATE PREPARE recovery;
