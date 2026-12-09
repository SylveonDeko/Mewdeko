-- Role requests: a member asks for a role in chat and the bot offers it with a button. Off until a server turns it on.
-- ChannelIds is a space separated list. Backoff ignores a member who triggers requests repeatedly inside a window.
-- Migration: 281-AddRoleRequests.sql

CREATE TABLE IF NOT EXISTS "RoleRequestSettings"
(
    "Id"                     SERIAL PRIMARY KEY,
    "GuildId"                NUMERIC(20, 0) NOT NULL UNIQUE,
    "Enabled"                BOOLEAN        NOT NULL DEFAULT FALSE,
    "UseSelfAssignable"      BOOLEAN        NOT NULL DEFAULT TRUE,
    "UseRoleMenus"           BOOLEAN        NOT NULL DEFAULT TRUE,
    "UseReactionRoles"       BOOLEAN        NOT NULL DEFAULT TRUE,
    "UseOnboarding"          BOOLEAN        NOT NULL DEFAULT TRUE,
    "ChannelIds"             TEXT           NOT NULL DEFAULT '',
    "CooldownSeconds"        INTEGER        NOT NULL DEFAULT 30,
    "ChannelCapPerMinute"    INTEGER        NOT NULL DEFAULT 5,
    "BackoffThreshold"       INTEGER        NOT NULL DEFAULT 3,
    "BackoffWindowSeconds"   INTEGER        NOT NULL DEFAULT 120,
    "BackoffSeconds"         INTEGER        NOT NULL DEFAULT 600,
    "MinMemberAgeMinutes"    INTEGER        NOT NULL DEFAULT 0,
    "ReplyWhenNotAssignable" BOOLEAN        NOT NULL DEFAULT FALSE,
    "DeleteAfterSeconds"     INTEGER        NOT NULL DEFAULT 60,
    "EmbedTitle"             TEXT,
    "EmbedDescription"       TEXT,
    "EmbedColor"             INTEGER,
    "DateAdded"              TIMESTAMP      NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS "RoleRequestKeywords"
(
    "Id"        SERIAL PRIMARY KEY,
    "GuildId"   NUMERIC(20, 0) NOT NULL,
    "RoleId"    NUMERIC(20, 0) NOT NULL,
    "Keyword"   TEXT           NOT NULL,
    "DateAdded" TIMESTAMP      NOT NULL DEFAULT NOW(),
    UNIQUE ("GuildId", "RoleId", "Keyword")
);

CREATE INDEX IF NOT EXISTS "IX_RoleRequestKeywords_GuildId" ON "RoleRequestKeywords" ("GuildId");
