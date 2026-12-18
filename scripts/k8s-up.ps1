<#
  Smart Bakery - Levanta el cluster Kubernetes local con kind (Fase 17).
  Requisitos: Docker Desktop corriendo, kubectl y kind.

  Uso:
    powershell -ExecutionPolicy Bypass -File scripts\k8s-up.ps1
#>
$ErrorActionPreference = 'Stop'
$Root    = Split-Path -Parent $PSScriptRoot
$Cluster = 'smart-bakery'
$Ns      = 'smart-bakery'

function Write-Step($msg) { Write-Host "`n==> $msg" -ForegroundColor Cyan }
function Invoke-Native {
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Fallo: $File $($Arguments -join ' ') (exit $LASTEXITCODE)" }
}

Write-Step 'Verificando prerequisitos'
docker info *> $null
if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop no esta corriendo.' }
Invoke-Native 'kubectl' @('version', '--client=true') | Out-Null
Invoke-Native 'kind' @('version') | Out-Null
Write-Host '    Docker, kubectl y kind disponibles.'

Write-Step "Creando cluster kind '$Cluster' (si no existe)"
$clusters = kind get clusters 2>$null
if ($clusters -notcontains $Cluster) {
    Invoke-Native 'kind' @('create', 'cluster', '--name', $Cluster)
} else {
    Write-Host "    El cluster '$Cluster' ya existe."
}

Write-Step 'Construyendo imagenes locales'
Invoke-Native 'docker' @('build', '-t', 'smart-bakery/backend:dev', (Join-Path $Root 'backend\SmartBakery'))
Invoke-Native 'docker' @('build', '--build-arg', 'VITE_API_URL=', '-t', 'smart-bakery/frontend:dev', (Join-Path $Root 'frontend\smart-bakery-web'))
Invoke-Native 'docker' @('build', '-t', 'smart-bakery/ml-service:dev', (Join-Path $Root 'ml-service'))

Write-Step 'Cargando imagenes en el cluster kind'
Invoke-Native 'kind' @('load', 'docker-image', 'smart-bakery/backend:dev', '--name', $Cluster)
Invoke-Native 'kind' @('load', 'docker-image', 'smart-bakery/frontend:dev', '--name', $Cluster)
Invoke-Native 'kind' @('load', 'docker-image', 'smart-bakery/ml-service:dev', '--name', $Cluster)

Write-Step 'Aplicando configuracion y secretos'
Invoke-Native 'kubectl' @('apply', '-f', (Join-Path $Root 'k8s\namespace.yaml'))
Invoke-Native 'kubectl' @('apply', '-f', (Join-Path $Root 'k8s\configmap.yaml'))

$pgUser = $env:POSTGRES_USER; if (-not $pgUser) { $pgUser = 'postgres' }
$pgPass = $env:POSTGRES_PASSWORD; if (-not $pgPass) { $pgPass = 'postgres' }
$jwtSecret = $env:JWT_SECRET; if (-not $jwtSecret) { $jwtSecret = 'k8s-dev-only-secret-change-me-0123456789abcdef' }
$mlKey = $env:ML_SERVICE_API_KEY; if (-not $mlKey) { $mlKey = '' }

Invoke-Native 'kubectl' @(
    '-n', $Ns, 'create', 'secret', 'generic', 'smart-bakery-secrets',
    "--from-literal=POSTGRES_USER=$pgUser",
    "--from-literal=POSTGRES_PASSWORD=$pgPass",
    '--from-literal=POSTGRES_DB=smart_bakery',
    "--from-literal=JWT_SECRET=$jwtSecret",
    "--from-literal=ML_SERVICE_API_KEY=$mlKey",
    '--dry-run=client', '-o', 'yaml'
) | kubectl apply -f -

Invoke-Native 'kubectl' @(
    '-n', $Ns, 'create', 'configmap', 'postgres-init',
    "--from-file=01-schema.sql=$(Join-Path $Root 'backend\SmartBakery\docker-init.sql')",
    "--from-file=02-seed-demo.sql=$(Join-Path $Root 'backend\SmartBakery\seed-demo-data.sql')",
    '--dry-run=client', '-o', 'yaml'
) | kubectl apply -f -

Write-Step 'Desplegando workloads'
foreach ($file in @('postgres.yaml', 'ml-service.yaml', 'backend.yaml', 'frontend.yaml')) {
    Invoke-Native 'kubectl' @('apply', '-f', (Join-Path $Root "k8s\$file"))
}

Write-Step 'Esperando a que los pods esten Ready'
Invoke-Native 'kubectl' @('-n', $Ns, 'rollout', 'status', 'statefulset/postgres', '--timeout=180s')
Invoke-Native 'kubectl' @('-n', $Ns, 'rollout', 'status', 'deployment/ml-service', '--timeout=180s')
Invoke-Native 'kubectl' @('-n', $Ns, 'rollout', 'status', 'deployment/backend', '--timeout=240s')
Invoke-Native 'kubectl' @('-n', $Ns, 'rollout', 'status', 'deployment/frontend', '--timeout=120s')

Write-Host "`nSmart Bakery esta corriendo en Kubernetes." -ForegroundColor Green
Write-Host 'Para abrirla en el navegador, ejecuta:' -ForegroundColor Yellow
Write-Host "  kubectl -n $Ns port-forward svc/frontend 5173:80"
Write-Host 'Luego abre http://localhost:5173 (catalogo demo ya cargado).'
Write-Host "Para eliminar el cluster: scripts\k8s-down.ps1"
