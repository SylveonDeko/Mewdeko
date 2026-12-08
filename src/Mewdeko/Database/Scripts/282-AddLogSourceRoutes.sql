-- Log source routes: logs about a channel or category go to a chosen log channel.
-- SourceId is a channel or a category.
-- Migration: 282-AddLogSourceRoutes.sql

CREATE TABLE IF NOT EXISTS "LogSourceRoutes"
(
    "Id"           SERIAL PRIMARY KEY,
    "GuildId"      NUMERIC(20, 0) NOT NULL,
    "SourceId"     NUMERIC(20, 0) NOT NULL,
    "LogChannelId" NUMERIC(20, 0) NOT NULL,
    "DateAdded"    TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_LogSourceRoutes_Unique" ON "LogSourceRoutes" ("GuildId", "SourceId");
