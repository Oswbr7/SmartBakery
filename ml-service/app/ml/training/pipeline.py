"""Pipeline de entrenamiento y comparación de modelos (Roadmap Fase 7).

Orden:
  1. Separación TEMPORAL (nunca aleatoria): train → validation → test.
  2. Baseline: promedio móvil de 7 días (rolling_mean_7).
  3. LinearRegression (con StandardScaler).
  4. RandomForestRegressor.
  5. Comparación con MAE, RMSE y R²; el ganador se elige por MAE de
     validación y se reporta su rendimiento en test (datos nunca vistos).
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Any

import numpy as np
import pandas as pd
from sklearn.ensemble import RandomForestRegressor
from sklearn.impute import SimpleImputer
from sklearn.inspection import permutation_importance
from sklearn.linear_model import LinearRegression
from sklearn.pipeline import Pipeline
from sklearn.preprocessing import StandardScaler

from app.ml.evaluation.metrics import regression_metrics
from app.ml.features.engineering import FEATURE_NAMES, TARGET


@dataclass
class TrainingResult:
    best_name: str
    metrics_by_model: dict[str, dict[str, dict[str, float]]]
    hyperparameters: dict[str, dict[str, Any]]
    bundle: dict[str, Any]


def temporal_split(
    df: pd.DataFrame,
    train_ratio: float = 0.7,
    val_ratio: float = 0.15,
) -> tuple[pd.DataFrame, pd.DataFrame, pd.DataFrame]:
    """Divide por fecha: 70% pasado, 15% validación, 15% futuro más reciente."""
    dates = np.sort(df["date"].unique())
    if len(dates) < 10:
        raise ValueError("Se necesitan al menos 10 fechas distintas para separar train/val/test.")

    n = len(dates)
    train_end = max(1, int(n * train_ratio))
    val_end = min(n - 1, max(train_end + 1, int(n * (train_ratio + val_ratio))))

    train_dates = set(dates[:train_end])
    val_dates = set(dates[train_end:val_end])
    test_dates = set(dates[val_end:])
    return (
        df[df["date"].isin(train_dates)].copy(),
        df[df["date"].isin(val_dates)].copy(),
        df[df["date"].isin(test_dates)].copy(),
    )


def train_and_compare(
    df: pd.DataFrame,
    prices: pd.Series,
    promo_discount_by_date: pd.Series,
    *,
    rf_estimators: int = 100,
    random_state: int = 42,
) -> TrainingResult:
    """Entrena LinearRegression y RandomForest y los compara contra el baseline."""
    train, val, test = temporal_split(df)

    models = {
        "linear_regression": Pipeline(
            [
                ("imputer", SimpleImputer(strategy="median")),
                ("scaler", StandardScaler()),
                ("regressor", LinearRegression()),
            ]
        ),
        "random_forest": RandomForestRegressor(
            n_estimators=rf_estimators,
            random_state=random_state,
            n_jobs=-1,
        ),
    }

    metrics_by_model: dict[str, dict[str, dict[str, float]]] = {}

    # Baseline: promedio de los últimos 7 días (sin entrenamiento).
    metrics_by_model["baseline_7d_avg"] = {
        "val": regression_metrics(val[TARGET], val["rolling_mean_7"]),
        "test": regression_metrics(test[TARGET], test["rolling_mean_7"]),
    }

    for name, estimator in models.items():
        estimator.fit(train[FEATURE_NAMES], train[TARGET])
        metrics_by_model[name] = {
            "val": regression_metrics(val[TARGET], estimator.predict(val[FEATURE_NAMES])),
            "test": regression_metrics(test[TARGET], estimator.predict(test[FEATURE_NAMES])),
        }

    best_name = min(models, key=lambda name: metrics_by_model[name]["val"]["mae"])

    hyperparameters = {
        "baseline_7d_avg": {"window_days": 7},
        "linear_regression": {"imputer_strategy": "median", "scaler": "standard"},
        "random_forest": {"n_estimators": rf_estimators, "random_state": random_state},
    }

    # Importancia por permutación sobre test (muestra de hasta 3,000 filas
    # para mantener rápido el entrenamiento en datasets grandes).
    test_sample = test.sample(min(len(test), 3000), random_state=random_state)
    perm = permutation_importance(
        models[best_name],
        test_sample[FEATURE_NAMES],
        test_sample[TARGET],
        n_repeats=5,
        random_state=random_state,
        scoring="neg_mean_absolute_error",
    )
    feature_importance = {
        name: round(float(importance), 4)
        for name, importance in sorted(
            zip(FEATURE_NAMES, perm.importances_mean, strict=True),
            key=lambda pair: pair[1],
            reverse=True,
        )
    }

    bundle = {
        "model": models[best_name],
        "algorithm": best_name,
        "feature_names": FEATURE_NAMES,
        "hyperparameters": hyperparameters,
        "feature_importance": feature_importance,
        "prices": prices.to_dict(),
        "promotion_intervals": _serialize_promotions(promo_discount_by_date),
        "trained_at": pd.Timestamp.now(tz="UTC").isoformat(),
        "train_end_date": pd.Timestamp(train["date"].max()).isoformat(),
        "best_by": "val_mae",
        "metrics": metrics_by_model[best_name],
    }

    return TrainingResult(
        best_name=best_name,
        metrics_by_model=metrics_by_model,
        hyperparameters=hyperparameters,
        bundle=bundle,
    )


def _serialize_promotions(promo_discount_by_date: pd.Series) -> list[dict]:
    """Convierte los días con promoción en intervalos compactos para guardarlos."""
    if promo_discount_by_date.empty:
        return []

    intervals: list[dict] = []
    for day, discount in promo_discount_by_date.sort_index().items():
        iso = pd.Timestamp(day).date().isoformat()
        if intervals and intervals[-1]["discount"] == float(discount):
            last_end = pd.Timestamp(intervals[-1]["end"]) + pd.Timedelta(days=1)
            if last_end.date().isoformat() == iso:
                intervals[-1]["end"] = iso
                continue
        intervals.append({"start": iso, "end": iso, "discount": float(discount)})

    return intervals
