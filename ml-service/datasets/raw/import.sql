-- Smart Bakery — Carga del dataset sintético en PostgreSQL.
-- Generado automáticamente por training/generate_dataset.py.
--
-- ⚠️ ATENCIÓN: este script BORRA el catálogo y las ventas existentes
-- (TRUNCATE) y los reemplaza con el dataset sintético. No toca usuarios.
-- El usuario sintético que registra las ventas se crea si no existe.
-- Ejecutar desde cualquier directorio con:
--   psql -U postgres -d smart_bakery -f datasets/raw/import.sql

\set ON_ERROR_STOP on

BEGIN;

INSERT INTO users (id, username, email, password_hash, role_id, is_active, created_at, updated_at)
VALUES ('c3a99fd0-19fe-591f-9578-d7146242dc6f', 'synthetic.employee', 'synthetic@smartbakery.local',
        'synthetic-user-not-for-login', '01920000-0000-7000-8000-000000000002', true, now(), now())
ON CONFLICT (id) DO NOTHING;

TRUNCATE sale_items, sales, promotions, products, categories CASCADE;

\copy categories FROM 'datasets/raw/categories.csv' WITH (FORMAT csv, HEADER true)
\copy products FROM 'datasets/raw/products.csv' WITH (FORMAT csv, HEADER true)
\copy promotions FROM 'datasets/raw/promotions.csv' WITH (FORMAT csv, HEADER true)
\copy sales FROM 'datasets/raw/sales.csv' WITH (FORMAT csv, HEADER true)
\copy sale_items FROM 'datasets/raw/sale_items.csv' WITH (FORMAT csv, HEADER true)

COMMIT;

-- Resumen: 6 promociones, 20021 ventas, 39512 renglones.
