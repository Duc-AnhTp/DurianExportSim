-- Backward-compatible migration for existing PortTrip Cloud ERP D1/SQLite databases.
-- Adds sticky assist badge column (used_auto_drive) defaulting existing rows to 0 (manual).
ALTER TABLE sessions ADD COLUMN used_auto_drive INTEGER NOT NULL DEFAULT 0 CHECK(used_auto_drive IN (0, 1));
