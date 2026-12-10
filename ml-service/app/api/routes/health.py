from typing import Annotated

from fastapi import APIRouter, Depends

from app.core.config import settings
from app.services.model_service import ModelService, get_model_service

router = APIRouter(tags=["health"])


@router.get("/health")
def health(service: Annotated[ModelService, Depends(get_model_service)]) -> dict:
    """Estado del servicio y del modelo de producción cargado."""
    model_status = service.status()
    return {
        "status": "healthy",
        "service": settings.app_name,
        **model_status,
    }
