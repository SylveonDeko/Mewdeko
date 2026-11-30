-- Custom messages for the new ticket log and the transcript post. Null keeps the built in embed.
-- Migration: 279-AddTicketLogAndTranscriptMessages.sql

ALTER TABLE "GuildTicketSettings"
    ADD COLUMN IF NOT EXISTS "LogMessageJson" TEXT;
ALTER TABLE "GuildTicketSettings"
    ADD COLUMN IF NOT EXISTS "TranscriptMessageJson" TEXT;
