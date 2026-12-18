"""Predicción con el modelo entrenado (Roadmap Fase 7 → Fase 8)."""

from __future__ import annotations

from datetime import date, timedelta
from pathlib import Path
from typing import Any

import joblib
import numpy as np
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


def _predict_row(bundle: dict[str, Any], row: pd.DataFrame) -> dict[str, Any]:
    """Predicción puntual + intervalo P10–P90 a partir de los árboles del Random Forest."""
    model = bundle["model"]
    features = row[bundle["feature_names"]]
    point = max(0.0, round(float(model.predict(features)[0]), 2))

    estimator = model.steps[-1][1] if hasattr(model, "steps") else model
    low: float | None = None
    high: float | None = None
    if hasattr(estimator, "estimators_"):
        tree_preds = np.array([tree.predict(features) for tree in estimator.estimators_])
        low = max(0.0, round(float(np.percentile(tree_preds, 10)), 2))
        high = max(0.0, round(float(np.percentile(tree_preds, 90)), 2))

    return {"quantity": point, "low": low, "high": high}


def predict_quantity(
    bundle: dict[str, Any],
    daily: pd.DataFrame,
    product_id: str,
    target_date: date,
) -> dict[str, Any]:
    """Predice un día usando historial estrictamente previo a target_date."""
    prices = pd.Series(bundle["prices"])
    promos = promotion_series_from_intervals(bundle["promotion_intervals"])

    row = next_day_feature_row(daily, pd.Timestamp(target_date), product_id, prices, promos)
    result = _predict_row(bundle, row)
    return {"prediction": result["quantity"], "low": result["low"], "high": result["high"]}


def forecast_product(
    bundle: dict[str, Any],
    daily: pd.DataFrame,
    product_id: str,
    start_date: date,
    days: int,
) -> list[dict[str, Any]]:
    """Pronóstico recursivo: cada día predicho alimenta los lags del día siguiente."""
    prices = pd.Series(bundle["prices"])
    promos = promotion_series_from_intervals(bundle["promotion_intervals"])

    history = daily[daily["product_id"] == product_id].copy()
    points: list[dict[str, Any]] = []

    for offset in range(days):
        current = pd.Timestamp(start_date + timedelta(days=offset))
        row = next_day_feature_row(history, current, product_id, prices, promos)
        result = _predict_row(bundle, row)
        points.append({"date": current.date(), **result})

        # Alimentar el historial con la predicción puntual para el siguiente día.
        history = pd.concat(
            [
                history,
                pd.DataFrame(
                    [{"date": current, "product_id": product_id, "quantity": result["quantity"]}]
                ),
            ],
            ignore_index=True,
        )

    return points


__all__ = [
    "FEATURE_NAMES",
    "forecast_product",
    "load_bundle",
    "predict_quantity",
    "promotion_series_from_intervals",
]
