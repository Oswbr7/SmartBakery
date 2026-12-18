import logging
import time

from fastapi import FastAPI, Request

from app.api.routes import health, models, prediction, training
from app.core.config import settings
from app.core.observability import correlation_id_var, new_correlation_id

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger("smart-bakery-ml")

app = FastAPI(title=settings.app_name, version="0.1.0")


@app.middleware("http")
async def correlation_middleware(request: Request, call_next):
    """Propaga X-Correlation-Id (React → .NET → Python) y registra la duración."""
    cid = request.headers.get("X-Correlation-Id") or new_correlation_id()
    token = correlation_id_var.set(cid)
    start = time.perf_counter()
    try:
        response = await call_next(request)
        response.headers["X-Correlation-Id"] = cid
        elapsed = (time.perf_counter() - start) * 1000
        logger.info(
            "%s %s -> %s (%.1fms) [cid=%s]",
            request.method, request.url.path, response.status_code, elapsed, cid,
        )
        return response
    finally:
        correlation_id_var.reset(token)


app.include_router(health.router)
app.include_router(prediction.router)
app.include_router(training.router)
app.include_router(models.router)
