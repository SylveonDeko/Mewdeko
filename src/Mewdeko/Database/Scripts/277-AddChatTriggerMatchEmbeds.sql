-- Migration: Lets a chat trigger also match the text in message embeds.
-- Version: 277
-- Date: 2026-11-26

ALTER TABLE "ChatTriggers"
    ADD COLUMN IF NOT EXISTS "MatchEmbeds" BOOLEAN NOT NULL DEFAULT FALSE;

-- Rollback script (commented):
-- ALTER TABLE "ChatTriggers" DROP COLUMN IF EXISTS "MatchEmbeds";
