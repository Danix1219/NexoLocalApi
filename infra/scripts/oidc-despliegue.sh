#!/usr/bin/env bash
# Prepara el despliegue sin contrasena (OIDC). Ejecutar en Azure Cloud Shell:
#   bash oidc-despliegue.sh <nombre-del-app-service>
# Crea una identidad administrada que solo puede operar ese sitio y que solo confia en el
# entorno `produccion` del repositorio. No crea ni imprime contrasenas.
set -euo pipefail

SITIO="${1:?Uso: bash oidc-despliegue.sh <nombre-del-app-service>}"
REPOSITORIO="Danix1219/NexoLocalApi"
ENTORNO="produccion"
IDENTIDAD="id-github-despliegue"

GRUPO=$(az webapp list --query "[?name=='${SITIO}'].resourceGroup | [0]" --output tsv)
[ -n "$GRUPO" ] || { echo "No hay un App Service llamado ${SITIO} en la suscripcion activa." >&2; exit 1; }
SITIO_ID=$(az webapp show --resource-group "$GRUPO" --name "$SITIO" --query id --output tsv)

az identity create --resource-group "$GRUPO" --name "$IDENTIDAD" --output none
CLIENT_ID=$(az identity show --resource-group "$GRUPO" --name "$IDENTIDAD" --query clientId --output tsv)
PRINCIPAL_ID=$(az identity show --resource-group "$GRUPO" --name "$IDENTIDAD" --query principalId --output tsv)

# GitHub puede mandar el subject con los IDs del dueno y del repositorio (formato inmutable);
# el 2026-12-01 llego asi y el formato sin IDs fue rechazado. Se registran los dos.
REPOSITORIO_IDS="Danix1219@172644279/NexoLocalApi@1443585638"
credencial() { # nombre, subject
  az identity federated-credential create --resource-group "$GRUPO" --identity-name "$IDENTIDAD" \
    --name "$1" \
    --issuer https://token.actions.githubusercontent.com \
    --subject "$2" \
    --audiences api://AzureADTokenExchange --output none
}
credencial github-produccion "repo:${REPOSITORIO}:environment:${ENTORNO}"
credencial github-produccion-ids "repo:${REPOSITORIO_IDS}:environment:${ENTORNO}"

# La identidad recien creada tarda en propagarse.
for intento in 1 2 3 4 5 6; do
  az role assignment create --assignee-object-id "$PRINCIPAL_ID" --assignee-principal-type ServicePrincipal \
    --role "Website Contributor" --scope "$SITIO_ID" --output none && break
  [ "$intento" -lt 6 ] || exit 1
  sleep 15
done

echo
echo "En GitHub: Settings > Environments > ${ENTORNO} > Environment variables. Crear:"
echo "  AZURE_DEPLOY_CLIENT_ID = ${CLIENT_ID}"
echo "  AZURE_TENANT_ID        = $(az account show --query tenantId --output tsv)"
echo "  AZURE_SUBSCRIPTION_ID  = $(az account show --query id --output tsv)"
echo "  AZURE_RESOURCE_GROUP   = ${GRUPO}"
echo "  AZURE_WEBAPP_NAME      = ${SITIO}"
echo "  AZURE_DEPLOY_OIDC      = true   (crearla al final)"
