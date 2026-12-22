# Smart Bakery

[![CI](https://github.com/Oswbr7/SmartBakery/actions/workflows/ci.yml/badge.svg)](https://github.com/Oswbr7/SmartBakery/actions/workflows/ci.yml)

Plataforma web para la gestión de una pastelería (productos, categorías, ventas y dashboard) con **predicción de demanda mediante Machine Learning** y un ciclo de vida MLOps completo (candidatos, promoción por MAE, tracking de experimentos y monitoreo en producción).

Documentación de diseño en [`Docs/`](Docs/) y **tour interactivo de aprendizaje** en [`Docs/project-tour.html`](Docs/project-tour.html) (ábrelo en tu navegador: arquitectura, decisiones técnicas, teoría con código real, flujos y checklist de progreso).

## Funcionalidades implementadas

| Módulo | Descripción | Roles |
|---|---|---|
| **Auth** | Registro, login con JWT + **refresh tokens con rotación**, logout con revocación, cambio de contraseña y bloqueo de 15 min tras 5 intentos fallidos | Todos |
| **Dashboard** | KPIs del día/mes, ventas en el tiempo, top productos, ingresos por categoría, **plan de producción semanal con stock** y gráfica Predicho vs Real | Todos |
| **Productos y Categorías** | CRUD completo, filtros, búsqueda, paginación, activar/desactivar, **stock con ingreso de producción** e **historial de precios** | Lectura: todos · Escritura: Admin |
| **Promociones** | CRUD por rango de fechas y **auto-aplicación de la mejor promoción vigente** al vender (el descuento manual tiene prioridad) | Lectura: todos · Escritura: Admin |
| **Ventas** | Registro con carrito, descuentos automáticos/manuales, historial filtrado por fechas y detalle. El backend calcula los totales y conserva el precio histórico | Todos |
| **Dashboard** | KPIs del día/mes, ventas en el tiempo, top productos, ingresos por categoría, producción sugerida a 7 días y **gráfica Predicho vs Real** | Todos |
| **Machine Learning** | Entrenamiento desde PostgreSQL (con respaldo CSV), split temporal sin data leakage, comparación baseline / Linear Regression / Random Forest, intervalos **P10–P90** y **importancia por permutación** | Servicio interno |
| **Predicciones y Pronóstico** | Predicción individual/por lote persistida con trazabilidad, historial y **pronóstico recursivo a 7/30 días** para planear producción | Todos |
| **MLOps (Modelos)** | Entrenamiento como *candidato*, promoción si `MAE_candidato < MAE_producción`, rechazo, dataset con huella SHA-256, experimentos en JSONB y monitoreo predicho vs real | Admin |
| **Gestión de usuarios** | Listar usuarios, cambiar rol y activar/desactivar cuentas (con protección para no auto-desactivarte) | Admin |

**Resultados del modelo actual** (dataset sintético de 2 años, split temporal 70/15/15):

| Modelo | Test MAE | Test RMSE | Test R² |
|---|---|---|---|
| Baseline (promedio 7 días) | 2.842 | 3.646 | 0.546 |
| Linear Regression | 2.570 | 3.323 | 0.623 |
| **Random Forest** | **2.494** | **3.272** | **0.634** |

## Stack

| Componente | Tecnología | Carpeta | Puerto dev |
|---|---|---|---|
| Frontend | React 19 + TypeScript + Vite, TanStack Query, Zustand, React Hook Form + Zod, shadcn/ui, Recharts, Vitest | `frontend/smart-bakery-web` | 5173 |
| Backend | .NET 10, ASP.NET Core, EF Core, MediatR (CQRS), FluentValidation, JWT, NSubstitute + xUnit v3 | `backend/SmartBakery` | 5001 (https) / 5000 |
| ML Service | Python 3.12+, FastAPI, Pandas, NumPy, Scikit-learn, Joblib, Ruff, Pytest | `ml-service` | 8000 |
| Base de datos | PostgreSQL (18 en local; 17 en CI) | — | 5432 |

**Arquitectura**: Modular Monolith con Clean Architecture (`API → Application → Domain ← Infrastructure`). El frontend **solo** se comunica con la API .NET; la API .NET es la única que llama al servicio Python.

## Prerequisitos

- Git
- .NET 10 SDK
- Node.js 20.19+ o 22.12+
- Python 3.12+ (requerido por `numpy 2.5.x`)
- PostgreSQL local

## Puesta en marcha rápida

### 1. Setup inicial (una sola vez)

```powershell
scripts\setup.cmd
```

Verifica prerequisitos, restaura paquetes NuGet, instala dependencias npm y crea el `.venv` de Python.

### 2. Certificado de desarrollo y secretos locales

```powershell
# Certificado HTTPS confiable para el navegador (evita ERR_CERT_AUTHORITY_INVALID)
dotnet dev-certs https --trust

cd backend\SmartBakery
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=smart_bakery;Username=postgres;Password=<tu-password>" --project src\SmartBakery.API
dotnet user-secrets set "Jwt:Secret" "<cadena-aleatoria-de-al-menos-32-caracteres>" --project src\SmartBakery.API

# Migraciones de la base de datos (incluye el seed de roles Admin y Employee)
dotnet tool restore
dotnet ef database update --project src\SmartBakery.Infrastructure --startup-project src\SmartBakery.API
```

### 3. Datos de ejemplo (opcionales)

```powershell
# Catálogo básico: 4 categorías y 11 productos (idempotente)
psql -U postgres -d smart_bakery -f backend\SmartBakery\seed-demo-data.sql

# Dataset sintético de 2 años (~20,000 ventas con estacionalidad) y carga a PostgreSQL
cd ml-service
.\.venv\Scripts\python -m training.generate_dataset --days 730 --seed 42
psql -U postgres -d smart_bakery -f datasets\raw\import.sql   # ATENCIÓN: reemplaza catálogo y ventas

# Entrenar el primer modelo (models/production/model_v1.joblib)
.\.venv\Scripts\python -m training.train
```

### 4. Levantar servicios

Con los 3 servicios en ventanas separadas:

```powershell
scripts\start-dev.cmd
```

O manualmente (una terminal por servicio):

```powershell
# ML Service (http://localhost:8000/docs)
cd ml-service
.\.venv\Scripts\python -m uvicorn app.main:app --reload --port 8000

# Backend (https://localhost:5001/swagger)
cd backend\SmartBakery
dotnet run --project src\SmartBakery.API --launch-profile https

# Frontend (http://localhost:5173)
cd frontend\smart-bakery-web
npm run dev
```

| Servicio | URL |
|---|---|
| Frontend | http://localhost:5173 |
| API (Swagger) | https://localhost:5001/swagger |
| API health (app + PostgreSQL) | https://localhost:5001/health |
| ML (docs) | http://localhost:8000/docs |
| ML health (modelo cargado) | http://localhost:8000/health |

### 5. Primer uso

1. Entra a `http://localhost:5173/register` y crea tu usuario (por defecto queda como `Employee`).
2. Para probar funciones de administración, promueve tu usuario en PostgreSQL y **vuelve a iniciar sesión** (el rol viaja en el token JWT):

```sql
UPDATE users SET role_id = '01920000-0000-7000-8000-000000000001' WHERE email = 'tu@email.com';
```

## Tests y calidad

**181 tests unitarios/integración + 1 flujo E2E en navegador** (125 backend · 32 frontend · 26 ML service). El backend incluye tests de integración contra PostgreSQL real en una base de datos dedicada (`smart_bakery_tests`), con un cliente ML simulado para no depender de Python en CI.

```powershell
# Backend (no usar --nologo: el runner Microsoft.Testing.Platform no lo soporta)
cd backend\SmartBakery ; dotnet test SmartBakery.slnx

# Frontend (con umbral de cobertura)
cd frontend\smart-bakery-web ; npm run lint ; npm run test:coverage ; npm run build

# ML Service (con umbral de cobertura >= 80%)
cd ml-service ; .\.venv\Scripts\python -m pytest --cov=app --cov=training --cov-fail-under=80 ; .\.venv\Scripts\python -m ruff check .
```

Además, la API aplica **rate limiting** en el login (5 intentos/minuto por IP → 429) y propaga `X-Correlation-Id` de punta a punta (React → .NET → Python) para rastrear requests y errores (`traceId`).

## Docker (opcional, Fase 16)

Si prefieres levantar todo sin instalar SDKs localmente:

```powershell
# Genera el dataset y entrena el modelo al menos una vez (o monta tus archivos locales)
docker compose build
docker compose up -d

# Si partes de cero sin datos en ml-service/datasets y ml-service/models:
docker compose run --rm ml-service python -m training.generate_dataset --days 730 --seed 42
docker compose run --rm ml-service python -m training.train
```

Abre **http://localhost:5173** (Nginx sirve el SPA y hace proxy de `/api` al backend).
PostgreSQL queda expuesto en `localhost:5433` (para no chocar con tu instalación local en 5432)
y el catálogo demo se carga solo en la primera inicialización. Variables opcionales en `.env.example`.

## Observabilidad (OpenTelemetry + Aspire Dashboard)

`docker compose up -d` levanta también un **Aspire Dashboard**: abre http://localhost:18888 para ver las **trazas distribuidas** de punta a punta (HTTP entrante → EF Core/SQL → HttpClient hacia Python → FastAPI) y los **logs estructurados**, con tiempos por span. Los servicios exportan por OTLP/HTTP a `http://aspire-dashboard:18890` (los puertos 18888/18889/18890 también se exponen en el host). Fuera de Docker Compose el tracing queda deshabilitado (se activa con `OpenTelemetry__OtlpEndpoint` en .NET o `OTEL_EXPORTER_OTLP_ENDPOINT` en Python).

## Kubernetes (opcional, Fase 17)

Manifiestos en `k8s/` (Namespace, ConfigMap, Secret, StatefulSet de PostgreSQL con PVC y seed, Deployments y Services de backend, frontend y ML service). Para levantarlo en local con **kind** (solo necesitas Docker Desktop, `kubectl` y `kind`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\k8s-up.ps1
kubectl -n smart-bakery port-forward svc/frontend 5173:80
# Abre http://localhost:5173

# Para eliminar el cluster:
powershell -ExecutionPolicy Bypass -File scripts\k8s-down.ps1
```

El script construye las imágenes, las carga al cluster, genera los secretos de desarrollo desde variables de entorno (o valores dev) y espera a que todos los pods estén `Ready`. El CI valida los manifiestos con `kubeconform` y levanta un cluster `kind` para verificar el despliegue real.

## CI

GitHub Actions (`.github/workflows/ci.yml`) se ejecuta en cada push y PR a `main` con tres jobs en paralelo: backend (con PostgreSQL 17 como service container), frontend (lint + test + build) y ML service (ruff + pytest). El "CD" real queda pendiente hasta definir un destino de despliegue.

## Estructura del repositorio

```text
SmartBakery/
├── Docs/                       # Especificación, arquitectura, API, DB, ML, MLOps y roadmap
├── backend/SmartBakery/
│   ├── src/                    # SmartBakery.API, Application, Domain e Infrastructure
│   ├── tests/                  # SmartBakery.UnitTests e IntegrationTests
│   └── seed-demo-data.sql      # Catálogo de ejemplo idempotente
├── frontend/smart-bakery-web/
│   ├── src/features/           # auth, dashboard, products, categories, sales, predictions, models
│   ├── src/components/ui/      # shadcn/ui + NativeSelect
│   └── tests/                  # Vitest + Testing Library
├── ml-service/
│   ├── app/                    # API FastAPI, schemas, features, training, evaluation, prediction
│   ├── training/               # generate_dataset.py y train.py (CLI)
│   ├── datasets/raw/           # CSV generados e import.sql (ignorados por git)
│   └── models/                 # production/, candidates/ y rejected/ (.joblib ignorados)
├── scripts/                    # setup y arranque local
└── .github/workflows/ci.yml
```

## Estado del roadmap

- ✅ **Fases 0–17**: MVP completo + versionado de modelos + MLOps + suite de tests + CI + Docker Compose + Kubernetes (kind).
- ⏳ **Opcionales**: Fase 15 (capturas en README) y Fases 16–17 (Docker / Kubernetes).
