"""Tests del generador del dataset sintético (Roadmap Fase 6)."""

from datetime import date

import pandas as pd
import pytest

from training.generate_dataset import (
    CATALOG,
    WEEKDAY_PROFILES,
    generate_sales,
    stable_id,
)

DAYS = 365
SEED = 42
END = date(2026, 12, 8)


@pytest.fixture(scope="module")
def dataset():
    return generate_sales(DAYS, SEED, END)


def _items_with_sale_date(
    sales: pd.DataFrame, items: pd.DataFrame, product_id: str
) -> pd.DataFrame:
    """Renglones de un producto con la fecha de su venta (join sales/items)."""
    product_items = items[items["product_id"] == product_id].copy()
    merged = product_items.merge(sales[["id", "sale_date"]], left_on="sale_id", right_on="id")
    return merged.drop(columns=["id_y"]).rename(columns={"id_x": "id"})


# ---------------------------------------------------------------------------
# Reproducibilidad
# ---------------------------------------------------------------------------


def test_same_seed_produces_identical_output(dataset):
    again = generate_sales(DAYS, SEED, END)
    for expected, actual in zip(dataset, again, strict=True):
        pd.testing.assert_frame_equal(expected, actual)


def test_different_seed_produces_different_sales(dataset):
    other = generate_sales(DAYS, 7, END)
    assert not dataset[3].equals(other[3])


def test_ids_are_stable():
    assert stable_id("product|Pastel de Chocolate") == stable_id("product|Pastel de Chocolate")


# ---------------------------------------------------------------------------
# Estructura del dataset
# ---------------------------------------------------------------------------


def test_sales_columns_match_database_schema(dataset):
    _, _, _, sales, items = dataset
    assert list(sales.columns) == [
        "id", "sale_date", "user_id", "subtotal", "discount_amount", "total_amount", "created_at",
    ]
    assert list(items.columns) == [
        "id", "sale_id", "product_id", "quantity", "unit_price", "discount_amount", "subtotal",
    ]


def test_sale_totals_are_consistent(dataset):
    _, _, _, sales, _ = dataset
    expected = (sales["subtotal"].astype(float) - sales["discount_amount"].astype(float)).round(2)
    actual = sales["total_amount"].astype(float).round(2)
    assert (expected == actual).all()


def test_every_item_belongs_to_a_generated_sale(dataset):
    _, _, _, sales, items = dataset
    sale_ids = set(sales["id"])
    assert items["sale_id"].isin(sale_ids).all()


def test_catalog_is_not_empty(dataset):
    categories, products, promotions, sales, items = dataset
    assert len(categories) == len({spec.category for spec in CATALOG})
    assert len(products) == len(CATALOG)
    assert len(promotions) > 0
    assert len(sales) > 0
    assert len(items) > 0


# ---------------------------------------------------------------------------
# Patrones de demanda (con seed fijo, deben cumplirse de forma estable)
# ---------------------------------------------------------------------------


def test_weekend_products_sell_more_on_weekends(dataset):
    """Pasteles (perfil weekend_peak) promedian más unidades sábado/domingo."""
    _, products, _, sales, items = dataset

    cake = products.loc[products["name"] == "Pastel de Chocolate"].iloc[0]
    cake_items = _items_with_sale_date(sales, items, cake["id"])
    cake_items["weekday"] = pd.to_datetime(cake_items["sale_date"]).dt.weekday
    units_by_day = cake_items.groupby("weekday")["quantity"].sum()

    profile = WEEKDAY_PROFILES["weekend_peak"]
    # Promedio de unidades en días con factor >= 1.3 (sáb/dom) vs el resto.
    weekend = units_by_day[[i for i, f in enumerate(profile) if f >= 1.3]].mean()
    weekday = units_by_day[[i for i, f in enumerate(profile) if f < 1.0]].mean()
    assert weekend > weekday


def test_december_has_higher_demand_than_february(dataset):
    _, products, _, sales, items = dataset

    cookie = products.loc[products["name"] == "Galleta de Chispas"].iloc[0]
    cookie_items = _items_with_sale_date(sales, items, cookie["id"])
    cookie_items["month"] = pd.to_datetime(cookie_items["sale_date"]).dt.month
    units_by_month = cookie_items.groupby("month")["quantity"].sum()

    assert units_by_month[12] > units_by_month[2]


def test_promotion_periods_boost_demand(dataset):
    """La Navidad (boost 1.5) vende más unidades/día que un periodo regular."""
    _, products, promotions, sales, items = dataset

    cake = products.loc[products["name"] == "Pastel de Chocolate"].iloc[0]
    cake_items = _items_with_sale_date(sales, items, cake["id"])
    dates = pd.to_datetime(cake_items["sale_date"]).dt.date

    navidad = promotions[promotions["name"].str.contains("Navideña")].iloc[0]
    promo_start = date.fromisoformat(navidad["start_date"])
    promo_end = date.fromisoformat(navidad["end_date"])

    in_promo = cake_items[(dates >= promo_start) & (dates <= promo_end)]
    out_promo = cake_items[(dates < promo_start) & (dates > promo_end)]

    promo_days = (promo_end - promo_start).days + 1
    regular_days = dates.size - promo_days

    assert len(in_promo) / promo_days > len(out_promo) / regular_days
