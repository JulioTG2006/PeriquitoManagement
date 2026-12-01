BEGIN;

DO $$
BEGIN
    IF current_database() <> 'periquito_db_dev' THEN
        RAISE EXCEPTION 'Esta migración solo puede ejecutarse en periquito_db_dev (actual: %)', current_database();
    END IF;
END $$;

ALTER TABLE orders ADD COLUMN IF NOT EXISTS cancellation_reason VARCHAR(30);
ALTER TABLE orders ADD COLUMN IF NOT EXISTS cancellation_details VARCHAR(500);
ALTER TABLE orders ADD COLUMN IF NOT EXISTS cancellation_notes VARCHAR(500);
ALTER TABLE orders ADD COLUMN IF NOT EXISTS cancelled_at TIMESTAMP WITH TIME ZONE;
ALTER TABLE orders ADD COLUMN IF NOT EXISTS cancelled_by_user_id BIGINT;

ALTER TABLE sales ADD COLUMN IF NOT EXISTS payment_method VARCHAR(10);
ALTER TABLE sales ADD COLUMN IF NOT EXISTS received_amount NUMERIC(12,2);
ALTER TABLE sales ADD COLUMN IF NOT EXISTS change_amount NUMERIC(12,2);
ALTER TABLE sales ADD COLUMN IF NOT EXISTS payment_reference VARCHAR(100);
ALTER TABLE sales ADD COLUMN IF NOT EXISTS yape_confirmed BOOLEAN;
ALTER TABLE sales ADD COLUMN IF NOT EXISTS cash_session_id BIGINT;

CREATE TABLE IF NOT EXISTS cash_sessions (
    id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    opened_at TIMESTAMP WITH TIME ZONE NOT NULL,
    opened_by_user_id BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    opening_cash NUMERIC(12,2) NOT NULL CHECK (opening_cash >= 0),
    opening_notes VARCHAR(500),
    closed_at TIMESTAMP WITH TIME ZONE,
    closed_by_user_id BIGINT REFERENCES users(id) ON DELETE RESTRICT,
    cash_sales NUMERIC(12,2),
    yape_sales NUMERIC(12,2),
    total_sales NUMERIC(12,2),
    sales_count BIGINT,
    cash_inflows NUMERIC(12,2),
    cash_withdrawals NUMERIC(12,2),
    expected_cash NUMERIC(12,2),
    counted_cash NUMERIC(12,2),
    verified_yape NUMERIC(12,2),
    cash_difference NUMERIC(12,2),
    yape_difference NUMERIC(12,2),
    closing_notes VARCHAR(500),
    difference_reason VARCHAR(500),
    CHECK ((closed_at IS NULL AND closed_by_user_id IS NULL) OR
           (closed_at IS NOT NULL AND closed_by_user_id IS NOT NULL AND counted_cash IS NOT NULL AND verified_yape IS NOT NULL))
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_cash_sessions_one_open
    ON cash_sessions ((TRUE)) WHERE closed_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_cash_sessions_opened_at ON cash_sessions(opened_at DESC);

CREATE TABLE IF NOT EXISTS cash_movements (
    id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    cash_session_id BIGINT NOT NULL REFERENCES cash_sessions(id) ON DELETE RESTRICT,
    movement_type VARCHAR(10) NOT NULL CHECK (movement_type IN ('Entrada', 'Retiro')),
    amount NUMERIC(12,2) NOT NULL CHECK (amount > 0),
    reason VARCHAR(250) NOT NULL CHECK (length(btrim(reason)) > 0),
    created_at TIMESTAMP WITH TIME ZONE NOT NULL,
    created_by_user_id BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_cash_movements_session_created_at ON cash_movements(cash_session_id, created_at);

DO $$ BEGIN
    ALTER TABLE orders ADD CONSTRAINT orders_cancelled_by_user_id_fkey
        FOREIGN KEY (cancelled_by_user_id) REFERENCES users(id) ON DELETE RESTRICT;
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;
DO $$ BEGIN
    ALTER TABLE orders ADD CONSTRAINT orders_cancellation_reason_check
        CHECK (cancellation_reason IS NULL OR cancellation_reason IN ('ClienteCancelo','ErrorRegistro','FaltaInsumos','DemoraAtencion','Otro'));
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;
DO $$ BEGIN
    ALTER TABLE orders ADD CONSTRAINT orders_cancellation_audit_check
        CHECK ((cancelled_at IS NULL AND cancelled_by_user_id IS NULL AND cancellation_reason IS NULL AND cancellation_details IS NULL)
            OR (cancelled_at IS NOT NULL AND cancelled_by_user_id IS NOT NULL AND cancellation_reason IS NOT NULL
                AND (cancellation_reason <> 'Otro' OR length(btrim(coalesce(cancellation_details,''))) > 0)));
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;
DO $$ BEGIN
    ALTER TABLE sales ADD CONSTRAINT sales_cash_session_id_fkey
        FOREIGN KEY (cash_session_id) REFERENCES cash_sessions(id) ON DELETE RESTRICT;
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;
DO $$ BEGIN
    ALTER TABLE sales ADD CONSTRAINT sales_payment_fields_check CHECK (
        (payment_method IS NULL AND received_amount IS NULL AND change_amount IS NULL AND payment_reference IS NULL AND yape_confirmed IS NULL AND cash_session_id IS NULL)
        OR (payment_method = 'Efectivo' AND received_amount IS NOT NULL AND received_amount >= total_amount AND change_amount IS NOT NULL AND change_amount = received_amount - total_amount
            AND payment_reference IS NULL AND yape_confirmed IS NULL AND cash_session_id IS NOT NULL)
        OR (payment_method = 'Yape' AND received_amount IS NOT NULL AND received_amount = total_amount AND change_amount = 0
            AND yape_confirmed IS TRUE AND cash_session_id IS NOT NULL));
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

COMMIT;
