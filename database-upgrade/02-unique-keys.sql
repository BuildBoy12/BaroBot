-- For the schema in Archive.zip. Back up, stop other writers and resolve
-- duplicates from 01-check.sql first. MySQL DDL commits independently.
-- Skip an equivalent unique key even if NHibernate gave it another name.
SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'GuildConfig' AND NON_UNIQUE = 0
    GROUP BY INDEX_NAME
    HAVING COUNT(*) = 1 AND MAX(COLUMN_NAME) = 'GuildId' AND COUNT(SUB_PART) = 0
), 'SELECT 1', 'ALTER TABLE GuildConfig ADD UNIQUE KEY UX_GuildConfig_Guild (GuildId)');
PREPARE apply_key FROM @ddl;
EXECUTE apply_key;
DEALLOCATE PREPARE apply_key;

SET @ddl = IF(EXISTS (
    SELECT 1 FROM information_schema.STATISTICS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Category' AND NON_UNIQUE = 0
    GROUP BY INDEX_NAME
    HAVING COUNT(*) = 2 AND GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX)
        IN ('GuildId,Name', 'Name,GuildId') AND COUNT(SUB_PART) = 0
), 'SELECT 1', 'ALTER TABLE Category ADD UNIQUE KEY UX_Category_Guild_Name (GuildId, Name)');
PREPARE apply_key FROM @ddl;
EXECUTE apply_key;
DEALLOCATE PREPARE apply_key;
