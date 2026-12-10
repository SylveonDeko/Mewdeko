-- Lets a server have its Anthropic model pick a role when a member describes one without naming it. Off by default.
-- Migration: 286-AddRoleRequestAi.sql

ALTER TABLE "RoleRequestSettings"
    ADD COLUMN IF NOT EXISTS "UseAi" BOOLEAN NOT NULL DEFAULT FALSE;
