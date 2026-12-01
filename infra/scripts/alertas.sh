#!/usr/bin/env bash
# Alertas por correo del App Service y de su plan. Ejecutar en Azure Cloud Shell:
#   bash alertas.sh <nombre-del-app-service> <correo-que-recibe-los-avisos>
# Las reglas de metricas pueden tener un costo mensual pequeno por regla.
# La regla de salud solo recibe datos si el sitio tiene Health check activado (/health/ready).
set -euo pipefail

SITIO="${1:?Uso: bash alertas.sh <app-service> <correo>}"
CORREO="${2:?Uso: bash alertas.sh <app-service> <correo>}"

GRUPO=$(az webapp list --query "[?name=='${SITIO}'].resourceGroup | [0]" --output tsv)
[ -n "$GRUPO" ] || { echo "No hay un App Service llamado ${SITIO} en la suscripcion activa." >&2; exit 1; }
SITIO_ID=$(az webapp show --resource-group "$GRUPO" --name "$SITIO" --query id --output tsv)
PLAN_ID=$(az webapp show --resource-group "$GRUPO" --name "$SITIO" --query appServicePlanId --output tsv)

az monitor action-group create --resource-group "$GRUPO" --name ag-nexo-avisos --short-name nexo \
  --action email responsable "$CORREO" --output none
GRUPO_AVISOS=$(az monitor action-group show --resource-group "$GRUPO" --name ag-nexo-avisos --query id --output tsv)

regla() { # nombre, recurso, condicion, severidad, descripcion
  az monitor metrics alert create --resource-group "$GRUPO" --name "$1" --scopes "$2" \
    --condition "$3" --window-size 5m --evaluation-frequency 5m --severity "$4" \
    --description "$5" --action "$GRUPO_AVISOS" --output none
  echo "Creada: $1"
}

regla nexo-errores-5xx "$SITIO_ID" "total Http5xx > 5" 1 "Mas de 5 errores 5xx en 5 minutos"
regla nexo-lentitud "$SITIO_ID" "avg HttpResponseTime > 3" 2 "Respuesta media de mas de 3 segundos"
regla nexo-salud "$SITIO_ID" "avg HealthCheckStatus < 100" 1 "Alguna instancia no supera la sonda de salud"
regla nexo-cpu "$PLAN_ID" "avg CpuPercentage > 80" 2 "CPU del plan por encima del 80 %"
regla nexo-memoria "$PLAN_ID" "avg MemoryPercentage > 85" 2 "Memoria del plan por encima del 85 %"

echo "Confirme la suscripcion si Azure envia un correo de aviso a esa direccion."
