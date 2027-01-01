-- Reference ONLY for installations predating Archive.zip. Inspect 01-check.sql
-- first and execute only missing changes on an offline backup. Not idempotent.
-- Check the original tables and column types against the NHibernate mappings.
-- Review any duplicates before adding uniqueness constraints.
ALTER TABLE Category ADD COLUMN BotOwned TINYINT(1) NOT NULL DEFAULT 0;
ALTER TABLE Category ADD COLUMN SelfAssignable TINYINT(1) NOT NULL DEFAULT 0;
ALTER TABLE Category ADD UNIQUE KEY UX_Category_CategoryId (CategoryId);
ALTER TABLE Category ADD UNIQUE KEY UX_Category_RoleId (RoleId);

-- Requires an existing SteamLink table. A legacy record stays inactive until reviewed.
ALTER TABLE SteamLink ADD COLUMN GuildId BIGINT UNSIGNED NOT NULL DEFAULT 0;
ALTER TABLE SteamLink ADD UNIQUE KEY UX_SteamLink_Guild_User (GuildId, UserId);

CREATE TABLE IF NOT EXISTS QuoteMessage (
    MessageId BIGINT UNSIGNED NOT NULL,
    GuildId BIGINT UNSIGNED NOT NULL,
    ChannelId BIGINT UNSIGNED NOT NULL,
    PRIMARY KEY (MessageId),
    KEY IX_QuoteMessage_Guild_Channel (GuildId, ChannelId)
) ENGINE=InnoDB;
-- Existing QuoteMessage tables still need the composite index from the mapping.
