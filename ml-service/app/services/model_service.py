"""Servicio de estado del ML Service: dataset, modelo activo y entrenamiento."""

from __future__ import annotations

import json
import threading
from datetime import date
from pathlib import Path
from typing import Any

import joblib
import pandas as pd

from app.core.config import settings
from app.ml.features.engineering import build_daily_series, prepare_training_frame, promotion_days
from app.ml.prediction.predictor import predict_quantity
from app.ml.training.pipeline import train_and_compare


class DatasetNotFoundError(FileNotFoundError):
    """No existen los CSV del dataset (hay que generarlos primero)."""


class ModelNotFoundError(FileNotFoundError):
    """Todavía no hay un modelo entrenado en models/production."""


class ModelService:
    """Mantiene en memoria el dataset diario y el modelo de producción activo."""

    def __init__(self, *, dataset_dir: Path | None = None, models_dir: Path | None = None) -> None:
        self.dataset_dir = dataset_dir or settings.dataset_path / "raw"
        self.models_dir = models_dir or settings.model_storage_path / "production"
        self._lock = threading.Lock()
        self._daily: pd.DataFrame | None = None
        self._products: pd.DataFrame | None = None
        self._bundle: dict[str, Any] | None = None
        self._metadata: dict[str, Any] | None = None

    # ------------------------------------------------------------------
    # Carga y caché
    # ------------------------------------------------------------------

    def _load_dataset(self) -> None:
        required = ["sales.csv", "sale_items.csv", "products.csv", "promotions.csv"]
        missing = [name for name in required if not (self.dataset_dir / name).exists()]
        if missing:
            raise DatasetNotFoundError(
                f"Missing dataset files in {self.dataset_dir}: {', '.join(missing)}. "
                "Run: python -m training.generate_dataset"
            )

        sales = pd.read_csv(self.dataset_dir / "sales.csv")
        items = pd.read_csv(self.dataset_dir / "sale_items.csv")
        self._products = pd.read_csv(self.dataset_dir / "products.csv")
        self._daily = build_daily_series(sales, items)

    def _latest_model_path(self) -> Path:
        versions = sorted(
            self.models_dir.glob("model_v*.joblib"),
            key=lambda p: int(p.stem.split("_v")[1]),
        )
        if not versions:
            raise ModelNotFoundError(
                f"No trained model found in {self.models_dir}. Run: POST /train"
            )
        return versions[-1]

    def ensure_loaded(self) -> None:
        """Carga perezosa del modelo de producción y del dataset diario."""
        if self._bundle is None:
            with self._lock:
                if self._bundle is None:
                    model_path = self._latest_model_path()
                    self._bundle = joblib.load(model_path)
                    meta_path = model_path.with_suffix(".metadata.json")
                    self._metadata = (
                        json.loads(meta_path.read_text(encoding="utf-8"))
                        if meta_path.exists()
                        else {}
                    )

        if self._daily is None:
            with self._lock:
                if self._daily is None:
                    self._load_dataset()

    # ------------------------------------------------------------------
    # Operaciones de la API
    # ------------------------------------------------------------------

    def status(self) -> dict[str, Any]:
        """Estado para /health: nunca lanza si falta modelo o dataset."""
        try:
            self.ensure_loaded()
        except (ModelNotFoundError, DatasetNotFoundError) as exc:
            return {"modelLoaded": False, "detail": str(exc)}

        assert self._metadata is not None
        return {
            "modelLoaded": True,
            "modelVersion": self._metadata.get("version"),
            "algorithm": self._metadata.get("algorithm"),
        }

    def predict(self, product_id: str, target_date: date) -> dict[str, Any]:
        self.ensure_loaded()
        assert self._daily is not None and self._products is not None and self._bundle is not None

        if product_id not in set(self._products["id"]):
            raise KeyError(product_id)

        prediction = predict_quantity(self._bundle, self._daily, product_id, target_date)
        return {
            "prediction": prediction,
            "modelVersion": self._metadata.get("version") if self._metadata else None,
            "algorithm": self._bundle["algorithm"],
        }

    def model_info(self) -> dict[str, Any]:
        self.ensure_loaded()
        assert self._metadata is not None
        return {
            "version": self._metadata.get("version"),
            "algorithm": self._metadata.get("algorithm"),
            "trainedAt": self._metadata.get("trained_at"),
            "trainEndDate": self._metadata.get("train_end_date"),
            "bestBy": self._bundle.get("best_by") if self._bundle else None,
        }

    def metrics(self) -> dict[str, Any]:
        self.ensure_loaded()
        assert self._metadata is not None and self._bundle is not None
        return {
            "version": self._metadata.get("version"),
            "bestModel": self._bundle["algorithm"],
            "metrics": self._metadata.get("metrics", {}),
        }

    def train(self, *, rf_estimators: int = 100, seed: int = 42) -> dict[str, Any]:
        """Entrena, evalúa, guarda una nueva versión en production y la activa."""
        self._load_dataset()
        assert self._daily is not None and self._products is not None

        # Promociones necesarias para features (se vuelve a leer junto al resto).
        promotions = pd.read_csv(self.dataset_dir / "promotions.csv")
        df = prepare_training_frame(self._daily, self._products, promotions)
        prices = self._products.set_index("id")["price"].astype(float)

        result = train_and_compare(
            df, prices, promotion_days(promotions), rf_estimators=rf_estimators, random_state=seed
        )

        self.models_dir.mkdir(parents=True, exist_ok=True)
        existing = [int(p.stem.split("_v")[1]) for p in self.models_dir.glob("model_v*.joblib")]
        version = max(existing, default=0) + 1
        model_path = self.models_dir / f"model_v{version}.joblib"

        joblib.dump(result.bundle, model_path)
        metadata = {
            "version": f"v{version}",
            "algorithm": result.best_name,
            "model_path": str(model_path),
            "trained_at": result.bundle["trained_at"],
            "train_end_date": result.bundle["train_end_date"],
            "rows": len(df),
            "metrics": result.metrics_by_model,
        }
        model_path.with_suffix(".metadata.json").write_text(
            json.dumps(metadata, indent=2), encoding="utf-8"
        )

        with self._lock:
            self._bundle = result.bundle
            self._metadata = metadata

        return {
            "version": metadata["version"],
            "algorithm": result.best_name,
            "rows": len(df),
            "metrics": result.metrics_by_model,
        }


_service: ModelService | None = None


def get_model_service() -> ModelService:
    """Singleton inyectable vía Depends(get_model_service)."""
    global _service
    if _service is None:
        _service = ModelService()
    return _service
