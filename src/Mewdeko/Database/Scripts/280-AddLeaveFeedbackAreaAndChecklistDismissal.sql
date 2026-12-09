-- The area an owner was trying to set up when they found Mewdeko confusing, and whether a guild closed the getting started checklist.
-- Migration: 280-AddLeaveFeedbackAreaAndChecklistDismissal.sql

ALTER TABLE "GuildLeaveFeedbacks"
    ADD COLUMN IF NOT EXISTS "ConfusingArea" TEXT NULL;

ALTER TABLE "GuildConfigs"
    ADD COLUMN IF NOT EXISTS "WizardChecklistDismissed" BOOLEAN NOT NULL DEFAULT FALSE;
