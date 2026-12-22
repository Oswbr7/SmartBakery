import logging
import time

from fastapi import FastAPI
from opentelemetry import trace
from opentelemetry.exporter.otlp.proto.http._log_exporter import OTLPLogExporter
from opentelemetry.exporter.otlp.proto.http.trace_exporter import OTLPSpanExporter
from opentelemetry.instrumentation.fastapi import FastAPIInstrumentor
from opentelemetry.instrumentation.logging import LoggingInstrumentor
from opentelemetry.sdk.logs import LoggerProvider
from opentelemetry.sdk.logs.export import BatchLogRecordProcessor
from opentelemetry.sdk.resources import Resource
from opentelemetry.sdk.trace import TracerProvider
from opentelemetry.sdk.trace.export import BatchSpanProcessor

from app.api.routes import health, models, prediction, training
from app.core.config import settings
from app.core.observability import correlation_id_var, new_correlation_id

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger("smart-bakery-ml")

app = FastAPI(title=settings.app_name, version="0.1.0")

# Trazas distribuidas (React -> .NET -> Python): exporta a OTLP cuando se
# configura el endpoint estándar OTEL_EXPORTER_OTLP_ENDPOINT (Docker Compose).
resource = Resource.create({"service.name": "smart-bakery-ml"})
trace_provider = TracerProvider(resource=resource)
trace.set_tracer_provider(trace_provider)

if settings.otel_exporter_otlp_endpoint:
    endpoint = settings.otel_exporter_otlp_endpoint.rstrip("/")
    trace_provider.add_span_processor(BatchSpanProcessor(OTLPSpanExporter(endpoint=endpoint)))

    log_provider = LoggerProvider(resource=resource)
    log_provider.add_log_record_processor(BatchLogRecordProcessor(OTLPLogExporter(endpoint=endpoint)))
    LoggingInstrumentor().instrument(logger_provider=log_provider)

FastAPIInstrumentor.instrument_app(app, tracer_provider=trace_provider)


@app.middleware("http")
async def correlation_middleware(request, call_next):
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
