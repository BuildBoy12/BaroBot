-- MySQL 8. Run on a restored copy first. The first two queries must return no rows.
SELECT GuildId, COUNT(*) AS Copies
FROM GuildConfig GROUP BY GuildId HAVING COUNT(*) > 1;

SELECT GuildId, LOWER(TRIM(Name)) AS NormalizedName, COUNT(*) AS Copies
FROM Category GROUP BY GuildId, LOWER(TRIM(Name)) HAVING COUNT(*) > 1;

-- Check for old schema versions before choosing the upgrade steps.
SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, COLLATION_NAME
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME IN ('GuildConfig', 'Category', 'SteamLink', 'QuoteMessage', 'GuildDeparture')
ORDER BY TABLE_NAME, ORDINAL_POSITION;

SELECT TABLE_NAME, INDEX_NAME, NON_UNIQUE,
       GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX) AS IndexedColumns
FROM information_schema.STATISTICS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME IN ('GuildConfig', 'Category', 'SteamLink', 'QuoteMessage', 'GuildDeparture')
GROUP BY TABLE_NAME, INDEX_NAME, NON_UNIQUE;

-- Current schemas only. These queries must also return no rows before 03-recovery.sql.
SELECT CategoryId, COUNT(*) AS Copies FROM Category GROUP BY CategoryId HAVING COUNT(*) > 1;
SELECT RoleId, COUNT(*) AS Copies FROM Category GROUP BY RoleId HAVING COUNT(*) > 1;
SELECT GuildId, UserId, COUNT(*) AS Copies FROM SteamLink GROUP BY GuildId, UserId HAVING COUNT(*) > 1;
SELECT MessageId, COUNT(*) AS Copies FROM QuoteMessage GROUP BY MessageId HAVING COUNT(*) > 1;

-- Every unique key participates in duplicate-key handling, even if it is invisible.
-- Expect zero rows. Review conflicting indexes manually before starting the bot.
SELECT INDEX_NAME, GROUP_CONCAT(COALESCE(COLUMN_NAME, '<expression>') ORDER BY SEQ_IN_INDEX) AS IndexedColumns
FROM information_schema.STATISTICS
WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'QuoteMessage' AND NON_UNIQUE = 0
GROUP BY INDEX_NAME
HAVING SUM(CASE WHEN COLUMN_NAME = 'MessageId' AND SUB_PART IS NULL THEN 1 ELSE 0 END) = 0;
