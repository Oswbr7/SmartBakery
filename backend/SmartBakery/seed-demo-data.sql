-- Smart Bakery — Datos de ejemplo para desarrollo local
-- Categorías y productos básicos para probar la UI (catálogo, ventas, dashboard).
--
-- Requiere: migraciones aplicadas (dotnet ef database update).
-- Ejecutar con psql:
--   psql -U postgres -d smart_bakery -f seed-demo-data.sql
--
-- El script es idempotente (ON CONFLICT DO NOTHING): puede correrse varias
-- veces sin duplicar ni fallar. NO crear usuarios ni ventas: esos datos
-- deben generarse con el dataset sintético (Fase 6) o desde la API.

INSERT INTO categories (id, name, description, is_active, created_at, updated_at) VALUES
  ('01920000-0000-7000-8000-000000000101', 'Pasteles',      'Pasteles y tortas completos',        true, now(), now()),
  ('01920000-0000-7000-8000-000000000102', 'Cheesecakes',   'Cheesecakes horneados y fríos',      true, now(), now()),
  ('01920000-0000-7000-8000-000000000103', 'Galletas',      'Galletas por pieza o docena',        true, now(), now()),
  ('01920000-0000-7000-8000-000000000104', 'Panes',         'Panes dulces y bollería',            true, now(), now())
ON CONFLICT (name) DO NOTHING;

INSERT INTO products (id, category_id, name, description, price, is_active, created_at, updated_at) VALUES
  ('01920000-0000-7000-8000-000000000201', '01920000-0000-7000-8000-000000000101', 'Pastel de Chocolate',        'Pastel de chocolate amargo con ganache',         350.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000202', '01920000-0000-7000-8000-000000000101', 'Pastel de Vainilla',         'Pastel clásico de vainilla con crema',           300.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000203', '01920000-0000-7000-8000-000000000101', 'Pastel Tres Leches',         'Pastel bañado en tres tipos de leche',           380.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000204', '01920000-0000-7000-8000-000000000101', 'Pastel de Fresa',            'Pastel con fresas naturales y chantilly',        360.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000205', '01920000-0000-7000-8000-000000000102', 'Cheesecake de Frutos Rojos', 'Con coulis de frambuesa y fresa',                320.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000206', '01920000-0000-7000-8000-000000000102', 'Cheesecake de Oreo',         'Base de galleta con trozos de chocolate',        340.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000207', '01920000-0000-7000-8000-000000000103', 'Galleta de Chispas',         'Galleta de mantequilla con chispas de chocolate',  25.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000208', '01920000-0000-7000-8000-000000000103', 'Galleta de Avena',           'Avena, canela y pasas',                          22.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000209', '01920000-0000-7000-8000-000000000104', 'Pan dulce Muerto',           'Panecito tradicional de temporada',              30.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000210', '01920000-0000-7000-8000-000000000104', 'Concha Clásica',             'Pan dulce espolvoreado con azúcar',              28.00, true, now(), now()),
  ('01920000-0000-7000-8000-000000000211', '01920000-0000-7000-8000-000000000101', 'Pastel de Zanahoria',        'Con frosting de queso crema (sin gluten)',       390.00, true, now(), now())
ON CONFLICT (id) DO NOTHING;
