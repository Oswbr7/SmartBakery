"""Tests adicionales de casos borde del ML Service (Fase 13)."""


import numpy as np
import pandas as pd
import pytest

from app.ml.features.engineering import (
    next_day_feature_row,
    promotion_days,
)
from app.ml.training.pipeline import temporal_split, train_and_compare
from app.services.model_service import ModelNotFoundError, ModelService


def test_overlapping_promotions_take_max_discount():
    promotions = pd.DataFrame(
        [
            {
                "id": "p1", "start_date": "2026-12-01",
                "end_date": "2026-12-10", "discount_percentage": "10.00",
            },
            {
                "id": "p2", "start_date": "2026-12-05",
                "end_date": "2026-12-07", "discount_percentage": "20.00",
            },
        ]
    )
    discounts = promotion_days(promotions)

    assert discounts[pd.Timestamp("2026-12-03")] == 10.0
    assert discounts[pd.Timestamp("2026-12-06")] == 20.0
    assert pd.Timestamp("2026-12-11") not in discounts


def test_next_day_feature_row_reconstructs_exact_history():
    start = pd.Timestamp("2026-01-01")
    dates = pd.date_range(start, periods=35, freq="D")
    product_id = "prod-1"
    daily = pd.DataFrame(
        {
            "date": dates,
            "product_id": product_id,
            # Día 0 → 1, Día 1 → 2, ..., Día 34 → 35
            "quantity": [float(i + 1) for i in range(35)],
        }
    )
    prices = pd.Series({product_id: 100.0})

    row = next_day_feature_row(
        daily, start + pd.Timedelta(days=35), product_id, prices, pd.Series(dtype=float)
    )

    assert row.iloc[0]["lag_1"] == 35.0
    assert row.iloc[0]["lag_7"] == 29.0
    assert row.iloc[0]["lag_14"] == 22.0
    assert row.iloc[0]["rolling_mean_7"] == pytest.approx(np.mean([29, 30, 31, 32, 33, 34, 35]))
    assert row.iloc[0]["rolling_mean_30"] == pytest.approx(np.mean(range(6, 36)))


def test_train_bundle_records_hyperparameters_and_split_order():
    start = pd.Timestamp("2026-01-01")
    dates = pd.date_range(start, periods=60, freq="D")
    df = pd.DataFrame(
        {
            "date": dates,
            "product_id": "p1",
            "quantity": np.arange(60, dtype=float) % 5,
            "day_of_week": dates.dayofweek,
            "month": dates.month,
            "is_weekend": (dates.dayofweek >= 5).astype(int),
            "price": 100.0,
            "is_promotion": 0,
            "promotion_discount": 0.0,
            "lag_1": 1.0,
            "lag_7": 2.0,
            "lag_14": 3.0,
            "rolling_mean_7": 2.5,
            "rolling_mean_30": 2.5,
        }
    )
    result = train_and_compare(
        df, pd.Series({"p1": 100.0}), pd.Series(dtype=float), rf_estimators=5
    )

    assert result.bundle["hyperparameters"]["random_forest"]["n_estimators"] == 5
    assert result.bundle["best_by"] == "val_mae"
    assert result.bundle["train_end_date"] < pd.Timestamp(df["date"].max()).isoformat()

    with pytest.raises(ValueError, match="10 fechas"):
        temporal_split(df.iloc[:5])


def test_model_service_status_without_artifacts(tmp_path):
    service = ModelService(
        dataset_dir=tmp_path / "data", models_dir=tmp_path / "models" / "production"
    )

    status = service.status()
    assert status["modelLoaded"] is False
    with pytest.raises(ModelNotFoundError):
        service.model_info()
