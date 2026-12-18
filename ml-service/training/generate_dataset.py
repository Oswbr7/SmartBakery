"""Generador del dataset sintético de ventas (Roadmap Fase 6).

Genera años de historial de ventas realista para entrenar Machine Learning:
estacionalidad semanal (fines de semana), estacionalidad mensual (Navidad,
Día de las Madres), tendencia anual por producto, promociones con boost de
demanda y variación aleatoria (Poisson).

El dataset es REPRODUCIBLE: mismo --seed, --days y --end producen los mismos
archivos byte a byte. Los ids son uuid5 deterministas.

Salida (en --out, por defecto datasets/raw):
  categories.csv, products.csv, promotions.csv,
  sales.csv, sale_items.csv, import.sql

import.sql carga todo en PostgreSQL con COPY. ATENCIÓN: borra el catálogo
y las ventas existentes (TRUNCATE) antes de cargar; no toca usuarios.

Uso:
  python -m training.generate_dataset --days 730 --seed 42
  psql -U postgres -d smart_bakery -f datasets/raw/import.sql
"""

from __future__ import annotations

import argparse
from dataclasses import dataclass
from datetime import UTC, date, datetime, time, timedelta
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5

import numpy as np
import pandas as pd

# Namespace fijo para que los uuid5 sean estables entre corridas.
UUID_NS = uuid5(NAMESPACE_URL, "smart-bakery-synthetic-dataset")


def stable_id(name: str) -> str:
    return str(uuid5(UUID_NS, name))


# ---------------------------------------------------------------------------
# Catálogo y perfiles de demanda
# ---------------------------------------------------------------------------

# Factores por día de la semana (lunes..domingo).
WEEKDAY_PROFILES = {
    # Pasteles y cheesecakes: se venden sobre todo en fin de semana.
    "weekend_peak": [0.75, 0.80, 0.85, 0.95, 1.15, 1.60, 1.45],
    # Galletas: demanda parecida toda la semana.
    "steady": [0.95, 1.00, 1.00, 1.05, 1.10, 1.20, 1.10],
    # Panes: pico suave en fin de semana y entre semana.
    "soft_peak": [1.10, 1.05, 1.00, 1.00, 1.05, 1.25, 1.15],
}

# Factores por mes (enero..diciembre): diciembre navideño, mayo (10 de mayo).
MONTH_FACTORS = [0.90, 0.95, 1.00, 1.00, 1.15, 1.00, 1.05, 1.00, 1.00, 1.05, 1.10, 1.50]


@dataclass(frozen=True)
class ProductSpec:
    category: str
    name: str
    price: float
    base_daily_demand: float
    weekday_profile: str
    yearly_growth: float  # fracción de crecimiento anual (0.10 = +10%)


CATALOG: list[ProductSpec] = [
    ProductSpec("Pasteles", "Pastel de Chocolate", 350.00, 8.0, "weekend_peak", 0.08),
    ProductSpec("Pasteles", "Pastel de Vainilla", 300.00, 6.0, "weekend_peak", 0.05),
    ProductSpec("Pasteles", "Pastel Tres Leches", 380.00, 5.0, "weekend_peak", 0.06),
    ProductSpec("Pasteles", "Pastel de Fresa", 360.00, 5.0, "weekend_peak", 0.06),
    ProductSpec("Pasteles", "Pastel de Zanahoria", 390.00, 2.0, "weekend_peak", 0.10),
    ProductSpec("Cheesecakes", "Cheesecake de Frutos Rojos", 320.00, 4.0, "weekend_peak", 0.07),
    ProductSpec("Cheesecakes", "Cheesecake de Oreo", 340.00, 4.0, "weekend_peak", 0.07),
    ProductSpec("Galletas", "Galleta de Chispas", 25.00, 14.0, "steady", 0.04),
    ProductSpec("Galletas", "Galleta de Avena", 22.00, 10.0, "steady", 0.03),
    ProductSpec("Galletas", "Galleta de Nuez", 28.00, 8.0, "steady", 0.03),
    ProductSpec("Panes", "Pan Dulce Surtido", 30.00, 12.0, "soft_peak", 0.02),
    ProductSpec("Panes", "Concha Clásica", 28.00, 12.0, "soft_peak", 0.02),
    ProductSpec("Panes", "Cuernito de Mantequilla", 32.00, 8.0, "soft_peak", 0.02),
]


@dataclass(frozen=True)
class PromotionSpec:
    name: str
    month: int  # 1-12
    day: int  # día de inicio
    length_days: int
    discount_percentage: float
    demand_boost: float


# Promociones recurrentes cada año del periodo generado.
PROMOTIONS: list[PromotionSpec] = [
    PromotionSpec("Promo Día de las Madres", 5, 5, 10, 10.0, 1.35),
    PromotionSpec("Promo Verano Dulce", 7, 1, 21, 10.0, 1.20),
    PromotionSpec("Promo Temporada Navideña", 12, 10, 16, 15.0, 1.50),
]

# Usuario sintético que "registra" todas las ventas generadas.
SYNTHETIC_USER_ID = stable_id("user|synthetic.employee")


# ---------------------------------------------------------------------------
# Generación
# ---------------------------------------------------------------------------


def _promotion_instances(start: date, end: date) -> list[tuple[PromotionSpec, date, date, str]]:
    """Instancia las promociones para cada año comprendido en [start, end]."""
    instances = []
    for year in range(start.year, end.year + 1):
        for spec in PROMOTIONS:
            promo_start = date(year, spec.month, spec.day)
            promo_end = promo_start + timedelta(days=spec.length_days - 1)
            if promo_end >= start and promo_start <= end:
                clipped_start = max(promo_start, start)
                clipped_end = min(promo_end, end)
                promo_id = stable_id(f"promo|{spec.name}|{year}")
                instances.append((spec, clipped_start, clipped_end, promo_id))
    return instances


def _expected_demand(product: ProductSpec, day: date, boost: float, period_start: date) -> float:
    """Demanda esperada (lambda del Poisson) para un producto en un día."""
    weekly = WEEKDAY_PROFILES[product.weekday_profile][day.weekday()]
    monthly = MONTH_FACTORS[day.month - 1]
    years_elapsed = (day - period_start).days / 365.0
    trend = 1.0 + product.yearly_growth * years_elapsed
    return product.base_daily_demand * weekly * monthly * trend * boost


def _random_sale_time(rng: np.random.Generator, day: date) -> datetime:
    """Hora de venta entre 6:30 y 20:30, más probable por la mañana."""
    seconds = int(rng.integers(6 * 3600 + 1800, 20 * 3600 + 1800))
    return datetime.combine(day, time.min, tzinfo=UTC) + timedelta(seconds=seconds)


def generate_sales(
    days: int,
    seed: int,
    end: date,
) -> tuple[pd.DataFrame, pd.DataFrame, pd.DataFrame, pd.DataFrame, pd.DataFrame]:
    """Genera los 5 DataFrames del dataset. Determinístico para (days, seed, end)."""
    rng = np.random.default_rng(seed)
    period_end = end
    period_start = end - timedelta(days=days - 1)

    promotions = _promotion_instances(period_start, period_end)

    categories = pd.DataFrame(
        [
            {
                "id": stable_id(f"category|{name}"),
                "name": name,
                "description": f"Categoría sintética: {name}",
                "is_active": True,
                "created_at": period_start.isoformat(),
                "updated_at": period_start.isoformat(),
            }
            for name in sorted({p.category for p in CATALOG})
        ]
    )

    products = pd.DataFrame(
        [
            {
                "id": stable_id(f"product|{spec.name}"),
                "category_id": stable_id(f"category|{spec.category}"),
                "name": spec.name,
                "description": (
                    f"Producto sintético generado con demanda base {spec.base_daily_demand}/día"
                ),
                "price": f"{spec.price:.2f}",
                "is_active": True,
                "stock": 100,
                "created_at": period_start.isoformat(),
                "updated_at": period_start.isoformat(),
            }
            for spec in CATALOG
        ]
    )

    promotions_df = pd.DataFrame(
        [
            {
                "id": promo_id,
                "name": spec.name,
                "description": (
                    f"Promoción sintética del {start} al {promo_end} "
                    f"(+{int((spec.demand_boost - 1) * 100)}% demanda)"
                ),
                "discount_percentage": f"{spec.discount_percentage:.2f}",
                "start_date": start.isoformat(),
                "end_date": promo_end.isoformat(),
                "is_active": True,
                "created_at": start.isoformat(),
            }
            for spec, start, promo_end, promo_id in promotions
        ]
    )

    product_ids = {spec.name: stable_id(f"product|{spec.name}") for spec in CATALOG}

    sales_rows: list[dict] = []
    items_rows: list[dict] = []
    sale_counter = 0

    for day in (period_start + timedelta(days=i) for i in range(days)):
        # Boost de la promoción activa ese día (si hay varias, gana la mayor).
        active_boost = max(
            (
                spec.demand_boost
                for spec, start, promo_end, _ in promotions
                if start <= day <= promo_end
            ),
            default=1.0,
        )

        # Unidades del día por producto, y se fraccionan en renglones de 1-4 unidades.
        day_lines: list[tuple[ProductSpec, int]] = []
        for spec in CATALOG:
            lam = _expected_demand(spec, day, active_boost, period_start)
            units = int(rng.poisson(max(lam, 0.01)))
            while units > 0:
                take = min(units, int(rng.integers(1, 5)))
                day_lines.append((spec, take))
                units -= take

        if not day_lines:
            continue

        rng.shuffle(day_lines)

        # Se agrupan 1-3 renglones por venta.
        idx = 0
        while idx < len(day_lines):
            take = min(int(rng.integers(1, 4)), len(day_lines) - idx)
            sale_lines = day_lines[idx : idx + take]
            idx += take

            sale_id = stable_id(f"sale|{day.isoformat()}|{sale_counter}")
            sale_counter += 1
            sale_date = _random_sale_time(rng, day)

            subtotal = round(sum(spec.price * qty for spec, qty in sale_lines), 2)
            # 8% de las ventas llevan un 5% de descuento global.
            discount = round(subtotal * 0.05, 2) if rng.random() < 0.08 else 0.0

            sales_rows.append(
                {
                    "id": sale_id,
                    "sale_date": sale_date.isoformat(),
                    "user_id": SYNTHETIC_USER_ID,
                    "subtotal": f"{subtotal:.2f}",
                    "discount_amount": f"{discount:.2f}",
                    "total_amount": f"{subtotal - discount:.2f}",
                    "created_at": sale_date.isoformat(),
                }
            )

            for line_idx, (spec, qty) in enumerate(sale_lines):
                amount = round(spec.price * qty, 2)
                items_rows.append(
                    {
                        "id": stable_id(f"item|{sale_id}|{line_idx}"),
                        "sale_id": sale_id,
                        "product_id": product_ids[spec.name],
                        "quantity": qty,
                        "unit_price": f"{spec.price:.2f}",
                        "discount_amount": "0.00",
                        "subtotal": f"{amount:.2f}",
                    }
                )

    sales = pd.DataFrame(sales_rows)
    items = pd.DataFrame(items_rows)

    return categories, products, promotions_df, sales, items


def write_import_sql(
    out_dir: Path, promotions_count: int, sales_count: int, items_count: int
) -> None:
    """Escribe import.sql: TRUNCATE + COPY desde los CSV (rutas absolutas)."""
    csv = lambda name: str(out_dir / name).replace("\\", "/")  # noqa: E731
    product_cols = (
        "id, category_id, name, description, price, is_active, stock, created_at, updated_at"
    )
    sales_cols = "id, sale_date, user_id, subtotal, discount_amount, total_amount, created_at"

    sql = f"""-- Smart Bakery — Carga del dataset sintético en PostgreSQL.
-- Generado automáticamente por training/generate_dataset.py.
--
-- ⚠️ ATENCIÓN: este script BORRA el catálogo y las ventas existentes
-- (TRUNCATE) y los reemplaza con el dataset sintético. No toca usuarios.
-- El usuario sintético que registra las ventas se crea si no existe.
-- Ejecutar desde cualquier directorio con:
--   psql -U postgres -d smart_bakery -f {csv("import.sql")}

\\set ON_ERROR_STOP on

BEGIN;

INSERT INTO users (id, username, email, password_hash, role_id, is_active, created_at, updated_at)
VALUES ('{SYNTHETIC_USER_ID}', 'synthetic.employee', 'synthetic@smartbakery.local',
        'synthetic-user-not-for-login', '01920000-0000-7000-8000-000000000002', true, now(), now())
ON CONFLICT (id) DO NOTHING;

TRUNCATE sale_items, sales, promotions, products, categories CASCADE;

\\copy categories FROM '{csv("categories.csv")}' WITH (FORMAT csv, HEADER true)
\\copy products ({product_cols}) FROM '{csv("products.csv")}' WITH (FORMAT csv, HEADER true)
\\copy promotions FROM '{csv("promotions.csv")}' WITH (FORMAT csv, HEADER true)
\\copy sales ({sales_cols}) FROM '{csv("sales.csv")}' WITH (FORMAT csv, HEADER true)
\\copy sale_items FROM '{csv("sale_items.csv")}' WITH (FORMAT csv, HEADER true)

COMMIT;

-- Resumen: {promotions_count} promociones, {sales_count} ventas, {items_count} renglones.
"""
    (out_dir / "import.sql").write_text(sql, encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser(description="Genera el dataset sintético de Smart Bakery.")
    parser.add_argument(
        "--days", type=int, default=730, help="Días de historial (default: 730 = 2 años)."
    )
    parser.add_argument(
        "--seed", type=int, default=42, help="Semilla para reproducibilidad (default: 42)."
    )
    parser.add_argument(
        "--end",
        type=date.fromisoformat,
        default=date.today(),
        help="Fecha final del historial ISO (AAAA-MM-DD, default: hoy).",
    )
    parser.add_argument(
        "--out", type=Path, default=Path("datasets/raw"), help="Directorio de salida."
    )
    args = parser.parse_args()

    if args.days < 30:
        parser.error("--days debe ser al menos 30 para que haya estacionalidad suficiente.")

    args.out.mkdir(parents=True, exist_ok=True)

    categories, products, promotions, sales, items = generate_sales(args.days, args.seed, args.end)

    categories.to_csv(args.out / "categories.csv", index=False)
    products.to_csv(args.out / "products.csv", index=False)
    promotions.to_csv(args.out / "promotions.csv", index=False)
    sales.to_csv(args.out / "sales.csv", index=False)
    items.to_csv(args.out / "sale_items.csv", index=False)
    write_import_sql(args.out, len(promotions), len(sales), len(items))

    print(f"Dataset generado en {args.out.resolve()}")
    print(
        f"  {len(categories)} categorías, {len(products)} productos, {len(promotions)} promociones"
    )
    print(f"  {len(sales)} ventas, {len(items)} renglones ({args.days} días, seed={args.seed})")
    print(f"Cargar en PostgreSQL: psql -U postgres -d smart_bakery -f {args.out / 'import.sql'}")


if __name__ == "__main__":
    main()
