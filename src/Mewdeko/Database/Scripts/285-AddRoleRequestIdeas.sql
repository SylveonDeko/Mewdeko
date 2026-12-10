-- Adds the staff channel that receives members' ideas for new roles. Null ignores them.
-- Migration: 285-AddRoleRequestIdeas.sql

ALTER TABLE "RoleRequestSettings"
    ADD COLUMN IF NOT EXISTS "IdeaChannelId" NUMERIC(20, 0);
