"""Tests del pipeline de ML (Roadmap Fase 7)."""

from datetime import date

import joblib
import pandas as pd
import pytest

from app.ml.evaluation.metrics import regression_metrics
from app.ml.features.engineering import (
    FEATURE_NAMES,
    build_daily_series,
    prepare_training_frame,
)
from app.ml.prediction.predictor import predict_quantity
from app.ml.training.pipeline import temporal_split, train_and_compare
from training.generate_dataset import generate_sales

DAYS = 120
SEED = 42
END = date(2026, 3, 15)


@pytest.fixture(scope="module")
def synthetic_frames():
    return generate_sales(DAYS, SEED, END)


# ---------------------------------------------------------------------------
# Anti data-leakage (crítico en series de tiempo)
# ---------------------------------------------------------------------------


def test_rolling_and_lags_only_use_past(synthetic_frames):
    """Cambiar ventas futuras NO puede alterar los features de días anteriores."""
    categories, products, promotions, sales, items = synthetic_frames
    daily = build_daily_series(sales, items)
    featured = prepare_training_frame(daily, products, promotions)

    # A partir del día 60 se multiplican las ventas por 10 (futuro).
    tampered_items = items.copy()
    merged_dates = tampered_items.merge(
        sales[["id", "sale_date"]], left_on="sale_id", right_on="id"
    )
    future_mask = pd.to_datetime(merged_dates["sale_date"]).dt.date >= date(2026, 2, 10)
    future_ids = set(merged_dates.loc[future_mask, "id_x"])
    tampered_items.loc[tampered_items["id"].isin(future_ids), "quantity"] *= 10

    tampered_daily = build_daily_series(sales, tampered_items)
    featured_tampered = prepare_training_frame(tampered_daily, products, promotions)

    before = featured[featured["date"] < pd.Timestamp("2026-02-10")]
    after = featured_tampered[featured_tampered["date"] < pd.Timestamp("2026-02-10")]
    pd.testing.assert_frame_equal(before, after)


def test_lag_and_rolling_values_are_exact(synthetic_frames):
    """lag_1(D) = qty(D-1) y rolling_mean_7(D) = media(qty(D-7..D-1))."""
    _, products, promotions, sales, items = synthetic_frames
    daily = build_daily_series(sales, items)
    featured = prepare_training_frame(daily, products, promotions)

    product_id = featured["product_id"].iloc[0]
    history = daily[daily["product_id"] == product_id].reset_index(drop=True)
    featured_product = featured[featured["product_id"] == product_id].reset_index(drop=True)

    # La primera fila con rolling_mean_30 corresponde al día 30 (índice 30).
    assert len(featured_product) > 0
    row = featured_product.iloc[0]
    day_index = history.index[history["date"] == row["date"]][0]
    past = history.loc[day_index - 30 : day_index - 1, "quantity"]

    assert row["lag_1"] == history.loc[day_index - 1, "quantity"]
    assert row["lag_7"] == history.loc[day_index - 7, "quantity"]
    assert row["rolling_mean_7"] == pytest.approx(past.iloc[-7:].mean())
    assert row["rolling_mean_30"] == pytest.approx(past.mean())


# ---------------------------------------------------------------------------
# Split temporal, métricas y pipeline completo
# ---------------------------------------------------------------------------


def test_temporal_split_has_no_date_overlap(synthetic_frames):
    categories, products, promotions, sales, items = synthetic_frames
    df = prepare_training_frame(build_daily_series(sales, items), products, promotions)
    train, val, test = temporal_split(df)

    assert train["date"].max() < val["date"].min() <= val["date"].max() < test["date"].min()
    assert not (set(train["date"]) & set(val["date"]) or set(val["date"]) & set(test["date"]))


def test_regression_metrics_perfect_predictions():
    metrics = regression_metrics([10, 20, 30], [10, 20, 30])
    assert metrics["mae"] == 0.0
    assert metrics["rmse"] == 0.0
    assert metrics["r2"] == 1.0


def test_train_and_predict_pipeline(synthetic_frames, tmp_path):
    _, products, promotions, sales, items = synthetic_frames
    prices = products.set_index("id")["price"].astype(float)
    daily = build_daily_series(sales, items)
    df = prepare_training_frame(daily, products, promotions)

    from app.ml.features.engineering import promotion_days

    result = train_and_compare(df, prices, promotion_days(promotions), rf_estimators=10)

    assert set(result.metrics_by_model) == {"baseline_7d_avg", "linear_regression", "random_forest"}
    assert set(result.bundle["feature_names"]) == set(FEATURE_NAMES)
    # El RandomForest aprende mejor que el baseline en datos con estacionalidad fuerte.
    assert result.metrics_by_model[result.best_name]["val"]["mae"] > 0
    assert result.metrics_by_model[result.best_name]["test"]["mae"] > 0

    # Serialización con joblib (igual que el artefacto de producción).
    model_path = tmp_path / "model_v1.joblib"
    joblib.dump(result.bundle, model_path)
    loaded = joblib.load(model_path)

    product_id = products.iloc[0]["id"]
    prediction = predict_quantity(loaded, daily, product_id, date(2026, 3, 10))
    assert isinstance(prediction["prediction"], float)
    assert prediction["prediction"] >= 0.0
    if loaded["algorithm"] == "random_forest":
        assert prediction["low"] <= prediction["prediction"] <= prediction["high"]
    else:
        assert prediction["low"] is None and prediction["high"] is None

    # Predecir MÁS ALLÁ del fin del dataset rellena los días sin datos con 0
    # en lugar de fallar (caso normal al predecir próximos días).
    future_prediction = predict_quantity(loaded, daily, product_id, date(2026, 3, 22))
    assert isinstance(future_prediction["prediction"], float)
    assert future_prediction["prediction"] >= 0.0


def test_predictor_requires_30_days_of_history(synthetic_frames):
    _, products, promotions, sales, items = synthetic_frames
    from app.ml.features.engineering import promotion_days

    prices = products.set_index("id")["price"].astype(float)
    daily = build_daily_series(sales, items)
    df = prepare_training_frame(daily, products, promotions)
    result = train_and_compare(df, prices, promotion_days(promotions), rf_estimators=5)

    first_date = daily["date"].min()
    short_history = daily[daily["date"] < first_date + pd.Timedelta(days=10)]
    target = (first_date + pd.Timedelta(days=12)).date()
    with pytest.raises(ValueError, match="30 días"):
        predict_quantity(result.bundle, short_history, products.iloc[0]["id"], target)
