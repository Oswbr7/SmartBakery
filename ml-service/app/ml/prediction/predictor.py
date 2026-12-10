"""Predicción con el modelo entrenado (Roadmap Fase 7 → Fase 8)."""

from __future__ import annotations

from datetime import date
from pathlib import Path
from typing import Any

import joblib
import pandas as pd

from app.ml.features.engineering import FEATURE_NAMES, next_day_feature_row


def promotion_series_from_intervals(intervals: list[dict]) -> pd.Series:
    """Reconstruye la serie fecha → % de descuento desde los intervalos guardados."""
    days: list[pd.Timestamp] = []
    discounts: list[float] = []
    for interval in intervals:
        dates = pd.date_range(interval["start"], interval["end"], freq="D")
        days.extend(dates)
        discounts.extend([float(interval["discount"])] * len(dates))

    if not days:
        return pd.Series(dtype=float)

    return pd.Series(discounts, index=pd.DatetimeIndex(days)).groupby(level=0).max()


def load_bundle(path: Path) -> dict[str, Any]:
    """Carga el artefacto .joblib generado por training/train.py."""
    return joblib.load(path)


def predict_quantity(
    bundle: dict[str, Any],
    daily: pd.DataFrame,
    product_id: str,
    target_date: date,
) -> float:
    """Predice las unidades de un producto para target_date usando historial previo.

    Nunca usa ventas de target_date ni posteriores: next_day_feature_row
    corta estrictamente antes de la fecha objetivo.
    """
    prices = pd.Series(bundle["prices"])
    promos = promotion_series_from_intervals(bundle["promotion_intervals"])

    row = next_day_feature_row(daily, pd.Timestamp(target_date), product_id, prices, promos)
    prediction = float(bundle["model"].predict(row[bundle["feature_names"]])[0])
    return max(0.0, round(prediction, 2))


# Las columnas del modelo se exportan para validar en tests/CLI.
__all__ = ["FEATURE_NAMES", "load_bundle", "predict_quantity", "promotion_series_from_intervals"]
