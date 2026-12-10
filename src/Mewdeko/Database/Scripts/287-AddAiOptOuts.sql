-- Members who opted out of AI lookups. Their past messages are left out of the assistant's message search and
-- their chat is never sent to a model for role requests. One row per user, across every server.
-- Migration: 287-AddAiOptOuts.sql

CREATE TABLE IF NOT EXISTS "AiOptOuts"
(
    "UserId"    NUMERIC(20, 0) PRIMARY KEY,
    "DateAdded" TIMESTAMP NOT NULL DEFAULT NOW()
);
