BEGIN;

DO $$
BEGIN
    IF current_database() <> 'periquito_db_dev' THEN
        RAISE EXCEPTION 'Esta migración solo puede ejecutarse en periquito_db_dev (actual: %)', current_database();
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS user_sessions (
    id UUID PRIMARY KEY,
    user_id BIGINT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    refresh_token_hash VARCHAR(64) NOT NULL,
    role_name VARCHAR(30) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL,
    expires_at TIMESTAMP WITH TIME ZONE NOT NULL,
    last_refreshed_at TIMESTAMP WITH TIME ZONE,
    revoked_at TIMESTAMP WITH TIME ZONE,
    CONSTRAINT user_sessions_expiry_check CHECK (expires_at > created_at),
    CONSTRAINT user_sessions_hash_format_check CHECK (refresh_token_hash ~ '^[A-F0-9]{64}$')
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_user_sessions_refresh_token_hash ON user_sessions(refresh_token_hash);
CREATE INDEX IF NOT EXISTS ix_user_sessions_user_active ON user_sessions(user_id, revoked_at, expires_at);

COMMIT;
