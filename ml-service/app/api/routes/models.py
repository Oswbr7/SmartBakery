from typing import Annotated

from fastapi import APIRouter, Depends, HTTPException

from app.api.schemas.ml import MetricsResponse, ModelInfoResponse
from app.services.model_service import (
    DatasetNotFoundError,
    ModelNotFoundError,
    ModelService,
    get_model_service,
)

router = APIRouter(tags=["models"])

ServiceDep = Annotated[ModelService, Depends(get_model_service)]


@router.get("/model", response_model=ModelInfoResponse, response_model_by_alias=True)
def get_model(service: ServiceDep) -> dict:
    """Información del modelo de producción activo."""
    try:
        return service.model_info()
    except (ModelNotFoundError, DatasetNotFoundError) as exc:
        raise HTTPException(status_code=404, detail=str(exc)) from exc


@router.get("/metrics", response_model=MetricsResponse, response_model_by_alias=True)
def get_metrics(service: ServiceDep) -> dict:
    """Métricas de validación/test de todos los modelos comparados en el último entrenamiento."""
    try:
        return service.metrics()
    except (ModelNotFoundError, DatasetNotFoundError) as exc:
        raise HTTPException(status_code=404, detail=str(exc)) from exc
