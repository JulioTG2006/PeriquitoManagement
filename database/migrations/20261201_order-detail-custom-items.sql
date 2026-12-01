BEGIN;

ALTER TABLE public.order_details
    ADD COLUMN IF NOT EXISTS observations VARCHAR(1000),
    ADD COLUMN IF NOT EXISTS custom_description VARCHAR(200);

ALTER TABLE public.order_details
    ALTER COLUMN dish_id DROP NOT NULL,
    ALTER COLUMN unit_cost DROP NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_order_details_item_kind'
          AND conrelid = 'public.order_details'::regclass
    ) THEN
        ALTER TABLE public.order_details
            ADD CONSTRAINT ck_order_details_item_kind
            CHECK (
                (dish_id IS NOT NULL AND custom_description IS NULL AND unit_cost IS NOT NULL)
                OR
                (dish_id IS NULL AND NULLIF(BTRIM(custom_description), '') IS NOT NULL AND unit_cost IS NULL)
            );
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_order_details_custom_price'
          AND conrelid = 'public.order_details'::regclass
    ) THEN
        ALTER TABLE public.order_details
            ADD CONSTRAINT ck_order_details_custom_price
            CHECK (dish_id IS NOT NULL OR unit_price > 0);
    END IF;
END $$;

ALTER TABLE public.sales
    ALTER COLUMN gross_profit DROP NOT NULL;

COMMIT;
