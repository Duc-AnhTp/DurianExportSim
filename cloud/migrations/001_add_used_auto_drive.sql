-- 为已有数据库添加辅助驾驶标记，旧记录默认未使用。
ALTER TABLE sessions ADD COLUMN used_auto_drive INTEGER NOT NULL DEFAULT 0 CHECK(used_auto_drive IN (0, 1));
