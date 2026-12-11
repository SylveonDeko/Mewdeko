-- Warnings the AI assistant gave members who abused it. They stay when a member clears their conversation, expire
-- after seven days and are removed when staff lift a block.
-- Migration: 290-AddAiWarnings.sql

CREATE TABLE IF NOT EXISTS "AiWarnings"
(
    "Id"        SERIAL PRIMARY KEY,
    "GuildId"   NUMERIC(20, 0) NOT NULL,
    "UserId"    NUMERIC(20, 0) NOT NULL,
    "Reason"    TEXT           NOT NULL DEFAULT '',
    "DateAdded" TIMESTAMP      NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS "IX_AiWarnings_GuildId_UserId" ON "AiWarnings" ("GuildId", "UserId");
