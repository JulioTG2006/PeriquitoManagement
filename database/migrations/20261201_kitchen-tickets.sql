DO $$
BEGIN
    IF current_database() <> 'periquito_db_dev' THEN
        RAISE EXCEPTION 'This migration is restricted to periquito_db_dev (current database: %)', current_database();
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS public.kitchen_tickets (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    order_id bigint NOT NULL REFERENCES public.orders(id) ON DELETE RESTRICT,
    sequence_number integer NOT NULL CHECK (sequence_number > 0),
    type varchar(20) NOT NULL CHECK (type IN ('Inicial', 'Adicional', 'Correccion', 'Anulacion')),
    created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_by_user_id bigint NOT NULL REFERENCES public.users(id) ON DELETE RESTRICT,
    idempotency_key uuid NOT NULL,
    reason varchar(250),
    CONSTRAINT ux_kitchen_tickets_order_sequence UNIQUE (order_id, sequence_number),
    CONSTRAINT ux_kitchen_tickets_idempotency_key UNIQUE (idempotency_key)
);

CREATE TABLE IF NOT EXISTS public.kitchen_ticket_lines (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    kitchen_ticket_id bigint NOT NULL REFERENCES public.kitchen_tickets(id) ON DELETE RESTRICT,
    source_order_detail_id bigint NOT NULL,
    action varchar(20) NOT NULL CHECK (action IN ('Preparar', 'Correccion', 'Anulacion')),
    item_name varchar(200) NOT NULL,
    quantity integer NOT NULL CHECK (quantity >= 0),
    previous_quantity integer CHECK (previous_quantity IS NULL OR previous_quantity >= 0),
    observations varchar(1000),
    previous_observations varchar(1000),
    reference_ticket_id bigint REFERENCES public.kitchen_tickets(id) ON DELETE RESTRICT
);

CREATE INDEX IF NOT EXISTS ix_kitchen_ticket_lines_ticket_id
    ON public.kitchen_ticket_lines (kitchen_ticket_id);
