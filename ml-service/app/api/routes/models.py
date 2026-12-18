from typing import Annotated

from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel

from app.api.schemas.ml import MetricsResponse, ModelInfoResponse
from app.core.security import verify_api_key
from app.services.model_service import (
    DatasetNotFoundError,
    ModelNotFoundError,
    ModelService,
    get_model_service,
)

router = APIRouter(tags=["models"], dependencies=[Depends(verify_api_key)])

ServiceDep = Annotated[ModelService, Depends(get_model_service)]


class RejectResponse(BaseModel):
    version: str
    status: str


@router.get("/model", response_model=ModelInfoResponse, response_model_by_alias=True)
def get_model(service: ServiceDep) -> dict:
    """Información del modelo de producción activo."""
    try:
        return service.model_info()
    except (ModelNotFoundError, DatasetNotFoundError) as exc:
        raise HTTPException(status_code=404, detail=str(exc)) from exc


@router.get("/metrics", response_model=MetricsResponse, response_model_by_alias=True)
def get_metrics(service: ServiceDep) -> dict:
    """Métricas de validación/test del modelo en producción."""
    try:
        return service.metrics()
    except (ModelNotFoundError, DatasetNotFoundError) as exc:
        raise HTTPException(status_code=404, detail=str(exc)) from exc


@router.post(
    "/models/{version}/promote", response_model=ModelInfoResponse, response_model_by_alias=True
)
def promote_model(version: str, service: ServiceDep) -> dict:
    """Mueve un modelo candidato a producción y lo activa."""
    try:
        return service.promote(version)
    except ModelNotFoundError as exc:
        raise HTTPException(status_code=404, detail=str(exc)) from exc
    except DatasetNotFoundError as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc


@router.post("/models/{version}/reject", response_model=RejectResponse)
def reject_model(version: str, service: ServiceDep) -> dict:
    """Mueve un modelo candidato a rejected/."""
    try:
        return service.reject(version)
    except ModelNotFoundError as exc:
        raise HTTPException(status_code=404, detail=str(exc)) from exc
