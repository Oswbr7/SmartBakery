from typing import Annotated

from fastapi import APIRouter, Depends, HTTPException

from app.api.schemas.ml import (
    ForecastRequest,
    ForecastResponse,
    PredictionRequest,
    PredictionResponse,
)
from app.core.security import verify_api_key
from app.services.model_service import (
    DatasetNotFoundError,
    ModelNotFoundError,
    ModelService,
    get_model_service,
)

router = APIRouter(tags=["prediction"], dependencies=[Depends(verify_api_key)])

ServiceDep = Annotated[ModelService, Depends(get_model_service)]


@router.post("/predict", response_model=PredictionResponse, response_model_by_alias=True)
def predict(request: PredictionRequest, service: ServiceDep) -> dict:
    try:
        return service.predict(request.product_id, request.date)
    except KeyError as exc:
        raise HTTPException(
            status_code=404, detail=f"Product '{request.product_id}' not found."
        ) from exc
    except ValueError as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc
    except (ModelNotFoundError, DatasetNotFoundError) as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc


@router.post("/forecast", response_model=ForecastResponse, response_model_by_alias=True)
def forecast(request: ForecastRequest, service: ServiceDep) -> dict:
    try:
        return service.forecast(request.product_ids, request.days)
    except KeyError as exc:
        raise HTTPException(status_code=404, detail=f"Product '{exc.args[0]}' not found.") from exc
    except ValueError as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc
    except (ModelNotFoundError, DatasetNotFoundError) as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc
