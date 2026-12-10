"""Feature engineering del dataset de ventas (Roadmap Fase 7, paso 2).

Regla anti data-leakage: TODOS los lags y medias móviles se calculan con
shift(1) — para predecir el día D solo se usan ventas hasta D-1. Usar la
venta del propio día D (o de días futuros) contaminaría el entrenamiento.
"""

from __future__ import annotations

import numpy as np
import pandas as pd

FEATURE_NAMES = [
    "day_of_week",
    "month",
    "is_weekend",
    "price",
    "is_promotion",
    "promotion_discount",
    "lag_1",
    "lag_7",
    "lag_14",
    "rolling_mean_7",
    "rolling_mean_30",
]

TARGET = "quantity"


def build_daily_series(sales: pd.DataFrame, items: pd.DataFrame) -> pd.DataFrame:
    """Agrega unidades vendidas por (product_id, día) y rellena días sin ventas con 0.

    Devuelve columnas [date, product_id, quantity] con cuadrícula completa
    desde la primera hasta la última venta (o el rango de items).
    """
    merged = items.merge(sales[["id", "sale_date"]], left_on="sale_id", right_on="id")
    dates_ts = pd.to_datetime(merged["sale_date"], utc=True)
    merged["date"] = dates_ts.dt.tz_localize(None).dt.normalize()

    daily = merged.groupby(["date", "product_id"], as_index=False)["quantity"].sum()
    daily["quantity"] = daily["quantity"].astype(float)

    # Rellenar días sin ventas de cada producto con 0 (un día sin venta es
    # información, no un dato faltante).
    dates = pd.date_range(daily["date"].min(), daily["date"].max(), freq="D")
    products = daily["product_id"].unique()
    grid = (
        pd.MultiIndex.from_product([dates, products], names=["date", "product_id"])
        .to_frame()
        .reset_index(drop=True)
    )

    return grid.merge(daily, on=["date", "product_id"], how="left").fillna({"quantity": 0.0})


def promotion_days(promotions: pd.DataFrame) -> pd.Series:
    """Mapea fecha (Timestamp) → mayor % de descuento activo ese día."""
    intervals = pd.DataFrame(
        {
            "date": pd.date_range("2000-01-01", "2000-01-01"),
            "promotion_discount": 0.0,
        }
    )
    ranges = []
    for row in promotions.itertuples(index=False):
        days = pd.date_range(str(row.start_date), str(row.end_date), freq="D")
        ranges.append(
            pd.DataFrame({"date": days, "promotion_discount": float(row.discount_percentage)})
        )

    if ranges:
        intervals = pd.concat(ranges, ignore_index=True)
        # Si dos promociones coinciden, se toma el mayor descuento.
        return intervals.groupby("date")["promotion_discount"].max()

    return pd.Series(dtype=float)


def add_features(
    daily: pd.DataFrame,
    prices: pd.Series,
    promo_discount_by_date: pd.Series,
) -> pd.DataFrame:
    """Agrega features calendario, promoción, lags y medias móviles.

    Requiere la cuadrícula diaria completa por producto (build_daily_series).
    """
    df = daily.sort_values(["product_id", "date"]).copy()
    dates = pd.to_datetime(df["date"])

    df["day_of_week"] = dates.dt.dayofweek
    df["month"] = dates.dt.month
    df["is_weekend"] = (dates.dt.dayofweek >= 5).astype(int)
    df["price"] = df["product_id"].map(prices).astype(float)
    df["promotion_discount"] = dates.map(promo_discount_by_date).fillna(0.0)
    df["is_promotion"] = (df["promotion_discount"] > 0).astype(int)

    # shift(1) ANTES de cualquier rolling: la media de los últimos 7 días
    # de un martes incluye lunes..martes-7, NUNCA el propio martes.
    grouped = df.groupby("product_id")["quantity"]
    df["lag_1"] = grouped.shift(1)
    df["lag_7"] = grouped.shift(7)
    df["lag_14"] = grouped.shift(14)
    df["rolling_mean_7"] = (
        grouped.apply(lambda s: s.shift(1).rolling(7, min_periods=7).mean())
        .reset_index(level=0, drop=True)
    )
    df["rolling_mean_30"] = (
        grouped.apply(lambda s: s.shift(1).rolling(30, min_periods=30).mean())
        .reset_index(level=0, drop=True)
    )

    return df.reset_index(drop=True)


def prepare_training_frame(
    daily: pd.DataFrame,
    products: pd.DataFrame,
    promotions: pd.DataFrame,
) -> pd.DataFrame:
    """Combina la serie diaria con catálogo/promociones y descarta filas sin historia."""
    prices = products.set_index("id")["price"].astype(float)
    featured = add_features(daily, prices, promotion_days(promotions))

    # Los primeros 30 días de cada producto no tienen rolling_mean_30:
    # no se pueden usar como ejemplos supervisados.
    return featured.dropna(subset=["rolling_mean_7", "rolling_mean_30"]).reset_index(drop=True)


def next_day_feature_row(
    history_daily: pd.DataFrame,
    target_date: pd.Timestamp,
    product_id: str,
    prices: pd.Series,
    promo_discount_by_date: pd.Series,
) -> pd.DataFrame:
    """Construye la fila de features para predecir target_date a partir del historial.

    Requiere al menos 30 días de historial previos a target_date.
    """
    history = history_daily[
        (history_daily["product_id"] == product_id) & (history_daily["date"] < target_date)
    ].sort_values("date")

    if len(history) < 30:
        raise ValueError(
            f"Se requieren al menos 30 días de historial para {product_id}; hay {len(history)}."
        )

    expected = pd.date_range(
        history["date"].iloc[0], target_date - pd.Timedelta(days=1), freq="D"
    )
    if len(expected) != len(history):
        # Si hay días sin registros o se predice más allá del último día del
        # historial, esos días sin venta cuentan como 0 unidades.
        padded = (
            expected.to_frame(name="date")
            .merge(history[["date", "quantity"]], on="date", how="left")
            .fillna({"quantity": 0.0})
        )
        padded["product_id"] = product_id
        history = padded

    # Fila centinela con quantity=NaN: solo sirve para calcular sus features;
    # los lags/rolling usan únicamente el historial real.
    sentinel = pd.DataFrame(
        {"date": [target_date], "product_id": [product_id], "quantity": [np.nan]}
    )
    combined = pd.concat([history, sentinel], ignore_index=True)

    featured = add_features(combined, prices, promo_discount_by_date)
    return featured.iloc[[-1]]
