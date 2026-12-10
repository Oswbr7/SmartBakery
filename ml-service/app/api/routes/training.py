from typing import Annotated

from fastapi import APIRouter, Depends, HTTPException, Query

from app.api.schemas.ml import TrainResponse
from app.services.model_service import DatasetNotFoundError, ModelService, get_model_service

router = APIRouter(tags=["training"])

ServiceDep = Annotated[ModelService, Depends(get_model_service)]


@router.post("/train", response_model=TrainResponse, response_model_by_alias=True)
def train(
    service: ServiceDep,
    rf_estimators: Annotated[int, Query(ge=1, le=500)] = 100,
    seed: int = 42,
) -> dict:
    """Entrena los modelos, compara contra el baseline y activa la nueva versión."""
    try:
        return service.train(rf_estimators=rf_estimators, seed=seed)
    except DatasetNotFoundError as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc
