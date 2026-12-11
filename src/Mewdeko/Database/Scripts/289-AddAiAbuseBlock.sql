-- Lets the assistant stop answering a member who keeps abusing it. Off until the server turns it on. A block is a
-- permission rule that staff lift from its log entry or with /utility ai unblock.
-- Migration: 289-AddAiAbuseBlock.sql

ALTER TABLE "GuildAiConfig"
    ADD COLUMN IF NOT EXISTS "AbuseBlockEnabled" BOOLEAN NOT NULL DEFAULT FALSE;
