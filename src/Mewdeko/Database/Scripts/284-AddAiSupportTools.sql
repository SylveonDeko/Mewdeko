-- Adds the lookup and staff copy settings of the AI assistant.
-- Migration: 284-AddAiSupportTools.sql

ALTER TABLE "GuildAiConfig"
    ADD COLUMN IF NOT EXISTS "SearchChannelIds" TEXT NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS "KnowledgeSites" TEXT NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS "TranscriptChannelId" NUMERIC(20, 0) NOT NULL DEFAULT 0;
