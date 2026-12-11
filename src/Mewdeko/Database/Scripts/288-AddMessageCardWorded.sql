-- Marks card designs saved with the wording of their own kind of message. Designs saved earlier still have text left at
-- the greet wording swapped when they are read, and keep their text as written once saved again.
-- Migration: 288-AddMessageCardWorded.sql

ALTER TABLE "MessageCards"
    ADD COLUMN IF NOT EXISTS "Worded" BOOLEAN NOT NULL DEFAULT FALSE;
