"""Schemas HTTP del ML Service (camelCase, como en Docs/Api.md)."""

from __future__ import annotations

from datetime import date
from typing import Any

from pydantic import BaseModel, ConfigDict, Field


class CamelModel(BaseModel):
    model_config = ConfigDict(populate_by_name=True)


class PredictionRequest(CamelModel):
    product_id: str = Field(alias="productId")
    date: date


class PredictionResponse(CamelModel):
    prediction: float
    model_version: str = Field(alias="modelVersion")
    algorithm: str
    low: float | None = None
    high: float | None = None


class ForecastRequest(CamelModel):
    days: int = Field(default=7, ge=1, le=30)
    product_ids: list[str] | None = Field(default=None, alias="productIds")


class ForecastDay(CamelModel):
    date: date
    quantity: float
    low: float | None = None
    high: float | None = None


class ProductForecast(CamelModel):
    product_id: str = Field(alias="productId")
    product_name: str = Field(alias="productName")
    total_quantity: float = Field(alias="totalQuantity")
    low_total: float | None = Field(default=None, alias="lowTotal")
    high_total: float | None = Field(default=None, alias="highTotal")
    daily: list[ForecastDay]


class ForecastResponse(CamelModel):
    start_date: date = Field(alias="startDate")
    days: int
    algorithm: str
    model_version: str = Field(alias="modelVersion")
    products: list[ProductForecast]


class ModelInfoResponse(CamelModel):
    version: str
    algorithm: str
    trained_at: str = Field(alias="trainedAt")
    train_end_date: str = Field(alias="trainEndDate")
    best_by: str = Field(alias="bestBy")
    feature_importance: dict[str, float] | None = Field(default=None, alias="featureImportance")


class MetricsResponse(CamelModel):
    version: str
    best_model: str = Field(alias="bestModel")
    metrics: dict[str, dict[str, dict[str, float]]]


class TrainResponse(CamelModel):
    version: str
    algorithm: str
    rows: int
    metrics: dict[str, dict[str, dict[str, float]]]
    dataset_version: str = Field(alias="datasetVersion")
    features: list[str]
    hyperparameters: dict[str, dict[str, Any]]
