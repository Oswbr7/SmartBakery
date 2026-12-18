"""Servicio de estado del ML Service: dataset, modelo activo y entrenamiento."""

from __future__ import annotations

import hashlib
import json
import logging
import threading
from datetime import date, timedelta
from pathlib import Path
from typing import Any

import joblib
import pandas as pd

from app.core.config import settings
from app.ml.features.engineering import (
    FEATURE_NAMES,
    build_daily_series,
    prepare_training_frame,
    promotion_days,
)
from app.ml.prediction.predictor import forecast_product, predict_quantity
from app.ml.training.pipeline import train_and_compare

logger = logging.getLogger(__name__)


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
        self._promotions: pd.DataFrame | None = None
        self._dataset_source: str = "csv"
        self._bundle: dict[str, Any] | None = None
        self._metadata: dict[str, Any] | None = None

    # ------------------------------------------------------------------
    # Carga y caché
    # ------------------------------------------------------------------

    def _load_dataset(self) -> None:
        if settings.database_url:
            try:
                self._load_dataset_from_postgres(settings.database_url)
                return
            except Exception as exc:
                logger.warning(
                    "PostgreSQL load failed (%s: %s); falling back to CSV files.",
                    type(exc).__name__, exc,
                )

        self._load_dataset_from_csv()

    def _load_dataset_from_csv(self) -> None:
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
        self._promotions = pd.read_csv(self.dataset_dir / "promotions.csv")
        self._daily = build_daily_series(sales, items)
        self._dataset_source = "csv"

    def _load_dataset_from_postgres(self, db_url: str) -> None:
        """Lee las tablas de negocio directamente (solo lectura) desde PostgreSQL."""
        import psycopg
        from psycopg.rows import dict_row

        def query_df(conn, sql: str) -> pd.DataFrame:
            with conn.cursor(row_factory=dict_row) as cur:
                return pd.DataFrame(cur.execute(sql).fetchall())

        with psycopg.connect(db_url, connect_timeout=5) as conn:
            products = query_df(
                conn,
                "SELECT id::text AS id, category_id::text AS category_id, name, description, "
                "price, is_active, created_at, updated_at FROM products WHERE is_active = true",
            )
            promotions = query_df(
                conn,
                "SELECT id::text AS id, name, description, discount_percentage, "
                "start_date, end_date, is_active, created_at "
                "FROM promotions WHERE is_active = true",
            )
            sales = query_df(
                conn,
                "SELECT id::text AS id, sale_date, user_id::text AS user_id, subtotal, "
                "discount_amount, total_amount, created_at FROM sales",
            )
            items = query_df(
                conn,
                "SELECT id::text AS id, sale_id::text AS sale_id, product_id::text AS product_id, "
                "quantity, unit_price, discount_amount, subtotal FROM sale_items",
            )

        if products.empty or sales.empty:
            raise DatasetNotFoundError("PostgreSQL has no active products or sales to train on.")

        # Mismos tipos que los CSV para reutilizar el pipeline sin cambios.
        products["price"] = products["price"].astype(float)
        if not promotions.empty:
            promotions["discount_percentage"] = promotions["discount_percentage"].astype(float)

        self._products = products
        self._promotions = promotions
        self._daily = build_daily_series(sales, items)
        self._dataset_source = "postgresql"

    def _next_forecast_start(self) -> date:
        assert self._daily is not None
        return max(self._daily["date"].max().date(), date.today()) + timedelta(days=1)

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
        # Recargar datos para incluir productos y ventas creados después del arranque.
        self._load_dataset()
        assert self._daily is not None and self._products is not None and self._bundle is not None

        if product_id not in set(self._products["id"]):
            raise KeyError(product_id)

        result = predict_quantity(self._bundle, self._daily, product_id, target_date)
        return {
            **result,
            "modelVersion": self._metadata.get("version") if self._metadata else None,
            "algorithm": self._bundle["algorithm"],
        }

    def forecast(self, product_ids: list[str] | None, days: int) -> dict[str, Any]:
        """Pronóstico recursivo (solo lectura: no persiste en PostgreSQL)."""
        self.ensure_loaded()
        self._load_dataset()
        assert self._daily is not None and self._products is not None and self._bundle is not None

        known_ids = set(self._products["id"])
        if product_ids is None:
            selected = list(self._products["id"])
        else:
            unknown = [pid for pid in product_ids if pid not in known_ids]
            if unknown:
                raise KeyError(unknown[0])
            selected = list(dict.fromkeys(product_ids))

        names = dict(zip(self._products["id"], self._products["name"], strict=True))
        start = self._next_forecast_start()

        products_forecast = []
        for pid in selected:
            points = forecast_product(self._bundle, self._daily, pid, start, days)
            low_values = [p["low"] for p in points if p["low"] is not None]
            high_values = [p["high"] for p in points if p["high"] is not None]
            products_forecast.append(
                {
                    "productId": pid,
                    "productName": names[pid],
                    "totalQuantity": round(sum(p["quantity"] for p in points), 2),
                    "lowTotal": round(sum(low_values), 2) if low_values else None,
                    "highTotal": round(sum(high_values), 2) if high_values else None,
                    "daily": points,
                }
            )

        return {
            "startDate": start,
            "days": days,
            "algorithm": self._bundle["algorithm"],
            "modelVersion": self._metadata.get("version") if self._metadata else None,
            "products": products_forecast,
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
            "featureImportance": self._bundle.get("feature_importance") if self._bundle else None,
        }

    def metrics(self) -> dict[str, Any]:
        self.ensure_loaded()
        assert self._metadata is not None and self._bundle is not None
        return {
            "version": self._metadata.get("version"),
            "bestModel": self._bundle["algorithm"],
            "metrics": self._metadata.get("metrics", {}),
        }

    def _all_model_versions(self) -> list[int]:
        """Versiones usadas en cualquier carpeta (para nunca reutilizar un número)."""
        root = self.models_dir.parent
        numbers = []
        for folder in ("production", "candidates", "rejected"):
            for path in (root / folder).glob("model_v*.joblib"):
                numbers.append(int(path.stem.split("_v")[1]))
        return sorted(numbers)

    def train(self, *, rf_estimators: int = 100, seed: int = 42) -> dict[str, Any]:
        """Entrena y guarda un CANDIDATO sin cambiar el modelo en producción.

        La promoción (o rechazo) la decide el backend .NET comparando métricas.
        """
        self._load_dataset()
        assert (
            self._daily is not None
            and self._products is not None
            and self._promotions is not None
        )

        promotions = self._promotions
        df = prepare_training_frame(self._daily, self._products, promotions)
        prices = self._products.set_index("id")["price"].astype(float)

        result = train_and_compare(
            df, prices, promotion_days(promotions), rf_estimators=rf_estimators, random_state=seed
        )

        version_number = max(self._all_model_versions(), default=0) + 1
        candidates_dir = self.models_dir.parent / "candidates"
        candidates_dir.mkdir(parents=True, exist_ok=True)
        model_path = candidates_dir / f"model_v{version_number}.joblib"

        joblib.dump(result.bundle, model_path)
        metadata = {
            "version": f"v{version_number}",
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

        return {
            "version": metadata["version"],
            "algorithm": result.best_name,
            "rows": len(df),
            "metrics": result.metrics_by_model,
            "datasetVersion": self._dataset_fingerprint(),
            "features": FEATURE_NAMES,
            "hyperparameters": result.hyperparameters,
        }

    def _dataset_fingerprint(self) -> str:
        """Huella del dataset usado: contenido de los CSV o hash de las filas de PostgreSQL."""
        if self._dataset_source == "postgresql":
            assert (
            self._daily is not None
            and self._products is not None
            and self._promotions is not None
        )
            digest = hashlib.sha256()
            for df, cols in (
                (self._products, ["id", "price", "is_active"]),
                (self._promotions, ["id", "discount_percentage", "start_date", "end_date"]),
                (self._daily, ["date", "product_id", "quantity"]),
            ):
                sub = df[cols].sort_values(cols[0]).astype(str)
                digest.update(pd.util.hash_pandas_object(sub, index=False).values.tobytes())
            return f"pg-sha256:{digest.hexdigest()[:16]}"

        digest = hashlib.sha256()
        for name in ("products.csv", "promotions.csv", "sales.csv", "sale_items.csv"):
            digest.update((self.dataset_dir / name).read_bytes())
        return f"sha256:{digest.hexdigest()[:16]}"

    def _candidate_path(self, version: str) -> Path:
        path = self.models_dir.parent / "candidates" / f"model_{version}.joblib"
        if not path.exists():
            raise ModelNotFoundError(f"Candidate '{version}' not found.")
        return path

    def promote(self, version: str) -> dict[str, Any]:
        """Mueve un candidato a production y lo activa para futuras predicciones."""
        with self._lock:
            candidate_path = self._candidate_path(version)
            meta_path = candidate_path.with_suffix(".metadata.json")
            metadata = json.loads(meta_path.read_text(encoding="utf-8"))
            bundle = joblib.load(candidate_path)

            self.models_dir.mkdir(parents=True, exist_ok=True)
            target_path = self.models_dir / candidate_path.name

            candidate_path.replace(target_path)
            candidate_path.with_suffix(".metadata.json").replace(
                target_path.with_suffix(".metadata.json")
            )

            bundle["promoted_at"] = pd.Timestamp.now(tz="UTC").isoformat()
            metadata["model_path"] = str(target_path)
            target_path.with_suffix(".metadata.json").write_text(
                json.dumps(metadata, indent=2), encoding="utf-8"
            )
            joblib.dump(bundle, target_path)

            self._bundle = bundle
            self._metadata = metadata

        return self.model_info()

    def reject(self, version: str) -> dict[str, Any]:
        """Mueve un candidato rechazado fuera de candidates/."""
        with self._lock:
            candidate_path = self._candidate_path(version)
            rejected_dir = self.models_dir.parent / "rejected"
            rejected_dir.mkdir(parents=True, exist_ok=True)

            candidate_path.replace(rejected_dir / candidate_path.name)
            candidate_path.with_suffix(".metadata.json").replace(
                rejected_dir / candidate_path.with_suffix(".metadata.json").name
            )

        return {"version": version, "status": "rejected"}


_service: ModelService | None = None


def get_model_service() -> ModelService:
    """Singleton inyectable vía Depends(get_model_service)."""
    global _service
    if _service is None:
        _service = ModelService()
    return _service
