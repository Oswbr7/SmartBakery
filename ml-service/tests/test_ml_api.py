"""Tests de integración HTTP del ML Service (Roadmap Fase 8)."""

from datetime import date

import pytest
from fastapi.testclient import TestClient

from app.core.config import settings
from app.main import app
from app.services.model_service import ModelService, get_model_service
from training.generate_dataset import generate_sales

END = date(2026, 3, 15)


def _write_dataset(out_dir, days: int = 90, seed: int = 42) -> None:
    categories, products, promotions, sales, items = generate_sales(days, seed, END)
    out_dir.mkdir(parents=True, exist_ok=True)
    categories.to_csv(out_dir / "categories.csv", index=False)
    products.to_csv(out_dir / "products.csv", index=False)
    promotions.to_csv(out_dir / "promotions.csv", index=False)
    sales.to_csv(out_dir / "sales.csv", index=False)
    items.to_csv(out_dir / "sale_items.csv", index=False)


@pytest.fixture()
def client(tmp_path):
    dataset_dir = tmp_path / "datasets" / "raw"
    models_dir = tmp_path / "models" / "production"
    _write_dataset(dataset_dir)

    service = ModelService(dataset_dir=dataset_dir, models_dir=models_dir)
    app.dependency_overrides[get_model_service] = lambda: service
    try:
        with TestClient(app) as test_client:
            yield test_client
    finally:
        app.dependency_overrides.clear()


def test_full_training_and_prediction_flow(client):
    # Antes de entrenar: health responde pero sin modelo cargado.
    health = client.get("/health", headers={"X-Correlation-Id": "cid-e2e-1"})
    assert health.status_code == 200
    assert health.json()["modelLoaded"] is False
    assert health.headers["X-Correlation-Id"] == "cid-e2e-1"

    # Entrenar → guarda un CANDIDATO (v1), sin activarlo todavía.
    train_response = client.post("/train", params={"rf_estimators": 5})
    assert train_response.status_code == 200
    trained = train_response.json()
    assert trained["version"] == "v1"
    assert trained["algorithm"] in {"linear_regression", "random_forest"}
    assert "random_forest" in trained["metrics"]
    assert trained["datasetVersion"].startswith("sha256:")
    assert len(trained["features"]) == 11
    assert trained["hyperparameters"]["random_forest"]["n_estimators"] == 5

    # Sin promover, /model sigue sin producción y /predict falla con 404.
    assert client.get("/model").status_code == 404

    # Promover v1 → pasa a producción y queda activo.
    promoted = client.post("/models/v1/promote")
    assert promoted.status_code == 200
    assert promoted.json()["version"] == "v1"

    model_info = client.get("/model")
    assert model_info.status_code == 200
    assert model_info.json()["version"] == "v1"

    metrics = client.get("/metrics")
    assert metrics.status_code == 200
    body = metrics.json()
    assert body["bestModel"] == trained["algorithm"]
    assert "test" in body["metrics"]["random_forest"]

    assert client.get("/health").json()["modelVersion"] == "v1"

    # POST /predict con un producto del dataset
    product_id = _first_product_id(client)
    pred_response = client.post("/predict", json={"productId": product_id, "date": "2026-03-10"})
    assert pred_response.status_code == 200
    prediction = pred_response.json()
    assert prediction["prediction"] >= 0.0
    if trained["algorithm"] == "random_forest":
        assert prediction["low"] <= prediction["prediction"] <= prediction["high"]
    assert prediction["modelVersion"] == "v1"

    # POST /forecast: pronóstico recursivo de 7 días
    forecast = client.post("/forecast", json={"days": 7, "productIds": [product_id]})
    assert forecast.status_code == 200
    fc = forecast.json()
    assert fc["days"] == 7
    assert len(fc["products"]) == 1
    assert len(fc["products"][0]["daily"]) == 7
    assert fc["products"][0]["totalQuantity"] >= 0.0
    if fc["algorithm"] == "random_forest":
        item = fc["products"][0]
        assert item["lowTotal"] <= item["totalQuantity"] <= item["highTotal"]

    # Un segundo entrenamiento genera el candidato v2 sin pisar la producción (v1).
    second = client.post("/train", params={"rf_estimators": 5})
    assert second.json()["version"] == "v2"
    assert client.get("/model").json()["version"] == "v1"

    # Rechazar v2 → no queda candidato para promover, producción sigue en v1.
    rejected = client.post("/models/v2/reject")
    assert rejected.status_code == 200
    assert rejected.json()["status"] == "rejected"
    assert client.post("/models/v2/promote").status_code == 404
    assert client.get("/model").json()["version"] == "v1"


def _first_product_id(client) -> str:
    # Se recupera del servicio inyectado en el fixture para no duplicar lógica.
    service = app.dependency_overrides[get_model_service]()
    service._load_dataset()
    assert service._products is not None
    return str(service._products.iloc[0]["id"])


def test_predict_unknown_product_returns_404(client):
    client.post("/train", params={"rf_estimators": 5})
    client.post("/models/v1/promote")
    response = client.post("/predict", json={"productId": "no-existe", "date": "2026-03-10"})
    assert response.status_code == 404


def test_predict_with_insufficient_history_returns_400(client):
    client.post("/train", params={"rf_estimators": 5})
    client.post("/models/v1/promote")
    product_id = _first_product_id(client)
    response = client.post("/predict", json={"productId": product_id, "date": "2025-12-20"})
    assert response.status_code == 400
    assert "30 días" in response.json()["detail"]


def test_api_key_enforced_when_configured(client):
    settings.ml_service_api_key = "internal-secret"
    try:
        assert client.get("/health").status_code == 200
        assert client.post("/train").status_code == 401
        assert client.get("/model").status_code == 401

        client.headers["X-Api-Key"] = "wrong"
        assert client.post("/train").status_code == 401

        client.headers["X-Api-Key"] = "internal-secret"
        assert client.post("/train", params={"rf_estimators": 5}).status_code == 200
        assert client.post("/models/v1/promote").status_code == 200
    finally:
        settings.ml_service_api_key = ""
        client.headers.pop("X-Api-Key", None)


def test_missing_dataset_returns_503(tmp_path):
    empty_service = ModelService(dataset_dir=tmp_path / "vacio", models_dir=tmp_path / "models")
    app.dependency_overrides[get_model_service] = lambda: empty_service
    try:
        with TestClient(app) as test_client:
            response = test_client.post("/train")
            assert response.status_code == 503
            predict = test_client.post("/predict", json={"productId": "x", "date": "2026-03-10"})
            assert predict.status_code == 503
    finally:
        app.dependency_overrides.clear()
