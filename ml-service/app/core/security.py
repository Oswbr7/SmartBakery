from fastapi import Header, HTTPException

from app.core.config import settings


def verify_api_key(x_api_key: str | None = Header(default=None)) -> None:
    """Protege los endpoints internos con X-Api-Key cuando la clave está configurada.

    En desarrollo local (sin clave configurada) no bloquea nada. /health queda
    público para los health checks.
    """
    expected = settings.ml_service_api_key
    if expected and x_api_key != expected:
        raise HTTPException(status_code=401, detail="Invalid or missing X-Api-Key.")
