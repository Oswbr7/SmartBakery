"""CLI de entrenamiento (Roadmap Fase 7).

Uso (desde ml-service/):
  python -m training.train
  python -m training.train --data-dir datasets/raw --rf-estimators 150

Genera models/production/model_v{N}.joblib y model_v{N}.metadata.json
(versionado incremental) e imprime la comparación baseline vs modelos.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import joblib
import pandas as pd

from app.ml.features.engineering import build_daily_series, prepare_training_frame, promotion_days
from app.ml.training.pipeline import train_and_compare


def next_model_version(models_dir: Path) -> tuple[int, Path]:
    """Siguiente versión disponible: model_v1.joblib, model_v2.joblib..."""
    existing = [int(p.stem.split("_v")[1]) for p in models_dir.glob("model_v*.joblib")]
    version = max(existing, default=0) + 1
    return version, models_dir / f"model_v{version}.joblib"


def print_comparison(metrics_by_model: dict) -> None:
    print("\nComparación de modelos (MAE / RMSE en unidades, R²):")
    header = (
        f"{'Modelo':<22} {'Val MAE':>9} {'Val RMSE':>9} {'Val R²':>8}   "
        f"{'Test MAE':>9} {'Test RMSE':>9} {'Test R²':>8}"
    )
    print(header)
    print("-" * 84)
    for name, metrics in metrics_by_model.items():
        val, test = metrics["val"], metrics["test"]
        print(
            f"{name:<22} {val['mae']:>9.3f} {val['rmse']:>9.3f} {val['r2']:>8.3f}   "
            f"{test['mae']:>9.3f} {test['rmse']:>9.3f} {test['r2']:>8.3f}"
        )


def main() -> None:
    parser = argparse.ArgumentParser(description="Entrena y compara los modelos de demanda.")
    parser.add_argument("--data-dir", type=Path, default=Path("datasets/raw"))
    parser.add_argument("--models-dir", type=Path, default=Path("models/production"))
    parser.add_argument("--rf-estimators", type=int, default=100)
    parser.add_argument("--seed", type=int, default=42)
    args = parser.parse_args()

    required = ["sales.csv", "sale_items.csv", "products.csv", "promotions.csv"]
    missing = [f for f in required if not (args.data_dir / f).exists()]
    if missing:
        raise SystemExit(
            f"Faltan archivos en {args.data_dir}: {', '.join(missing)}.\n"
            "Primero genera el dataset: python -m training.generate_dataset"
        )

    sales = pd.read_csv(args.data_dir / "sales.csv")
    items = pd.read_csv(args.data_dir / "sale_items.csv")
    products = pd.read_csv(args.data_dir / "products.csv")
    promotions = pd.read_csv(args.data_dir / "promotions.csv")

    daily = build_daily_series(sales, items)
    df = prepare_training_frame(daily, products, promotions)
    prices = products.set_index("id")["price"].astype(float)
    promos = promotion_days(promotions)

    result = train_and_compare(
        df, prices, promos, rf_estimators=args.rf_estimators, random_state=args.seed
    )
    print_comparison(result.metrics_by_model)

    args.models_dir.mkdir(parents=True, exist_ok=True)
    version, model_path = next_model_version(args.models_dir)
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
    metadata_path = model_path.with_suffix(".metadata.json")
    metadata_path.write_text(json.dumps(metadata, indent=2), encoding="utf-8")

    print(f"\nModelo ganador: {result.best_name} (menor MAE de validación)")
    print(f"Guardado: {model_path}")
    print(f"Metadata: {metadata_path}")


if __name__ == "__main__":
    main()
