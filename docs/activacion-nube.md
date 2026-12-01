# Activación: reglas de GitHub, telemetría, CDN, OIDC y alertas

Pasos que se hacen fuera del código. Sigue este orden. Nada de esto se ejecuta solo al integrar.

## Estado al 2026-12-01 (NEX-86)

| Paso | Estado |
|---|---|
| Checks finales obligatorios en `main` y `develop` | **Hecho**, comprobado con la API pública de GitHub |
| Entornos de producción | **Hecho:** `produccion` y `production` limitados a `main` y con revisor requerido. `staging` y `firma` sin reglas |
| Worker del CDN | **Publicado.** Una ruta ajena responde 404 y una imagen inexistente consulta a la API. **Falta ver `HIT` con una imagen real** |
| Aviso de privacidad, variables del CDN, telemetría, OIDC y alertas | Pendientes |

## 1. Pipelines obligatorios en GitHub

Las reglas de `main` y `develop` exigen `SDD / docs`, `Git / flow` y el check que resume todo el
pipeline. Se configuran en **Settings → Rules → Rulesets → Require status checks to pass**.

| Repositorio | Añadir | Se conserva |
|---|---|---|
| NexoLocalApi | `5 · Puerta de calidad` | `SDD / docs`, `Git / flow` |
| NexoLocalApp | `CI · todo verde` | `SDD / docs`, `Git / flow` |

Basta con el check final: falla si falla cualquiera de las etapas de las que depende. Exigir cada
trabajo por separado obliga a editar la regla cada vez que se añade un archivo de prueba.

- **No añadas** `Infra · terraform fmt y validate`: ese workflow solo corre cuando cambia `infra/`,
  y exigirlo dejaría esperando para siempre a los demás PR.
- **Aprobaciones:** pon `1` solo si otra persona con permiso de escritura va a revisar. GitHub no
  permite aprobar un PR propio; con una sola persona, la regla bloquearía todo.
- **No ejecutes `terraform apply` en `NexoLocalApp/infra/github` sin revisarlo:** crearía reglas
  adicionales a las actuales y escribiría variables con valores por omisión antiguos
  (por ejemplo `FLUTTER_VERSION`).

### Entornos de publicación

Configuración recomendada en **Settings → Environments** (ver el estado arriba):

| Repositorio | Entorno | Ramas permitidas | Revisor requerido |
|---|---|---|---|
| NexoLocalApi | `produccion` | `main` | Sí |
| NexoLocalApp | `production` | `main` | Sí |
| NexoLocalApp | `staging` | `release/*` | Opcional |
| NexoLocalApp | `firma` | `main`, `release/*` | Opcional |

Con una sola persona, añádete como revisora y deja **sin marcar** *Prevent self-review*: cada
publicación pedirá una confirmación manual. Si `NexoLocalApi` permite ejecutar el despliegue a mano,
restringir la rama evita publicar desde una rama de trabajo.

## 2. Telemetría: antes y después de desplegar

El código de NEX-85 activa Azure Monitor si existe `APPLICATIONINSIGHTS_CONNECTION_STRING`.

**Antes de llevarlo a `main`**

1. App Service → **Configuración → Variables de entorno**: mira si la variable existe. No copies su
   valor en capturas ni documentos.
2. Si vas a usar telemetría: en Application Insights revisa **Usage and estimated costs** y fija un
   **Daily cap** bajo; deja la retención en 30 días.
3. Confirma que el despliegue incluya el cambio que quita la IP y la cuenta del registro del límite de
   peticiones (ya integrado en `develop`).

**Qué se envía:** trazas de peticiones, dependencias HTTP, métricas, excepciones y registros. La ruta
de la petición incluye identificadores internos (por ejemplo `/v1/identity/profiles/{id}`). Una
excepción de un proveedor externo, como el correo, puede traer datos en su mensaje: hay que
comprobarlo con los datos reales.

**Después de desplegar** (Application Insights → Logs). Las tres consultas deben salir vacías o sin
valores reales:

```kusto
union traces, exceptions, requests, dependencies
| where timestamp > ago(1d)
| where tostring(pack_all()) matches regex @"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}"
| take 20
```

```kusto
requests | where timestamp > ago(1d) and url contains "access_token" | project url | take 10
```

```kusto
requests | where timestamp > ago(1d) | summarize count() by client_IP | take 10
```

En la segunda, el valor del parámetro debe aparecer oculto; no definas variables que desactiven esa
ocultación. En la tercera se espera `0.0.0.0` (Azure enmascara la IP por omisión). Si algo falla,
quita la variable de entorno: la API arranca igual sin telemetría.

**IP del cliente:** desde una red, pide más de 60 veces en un minuto
`/v1/discovery/categories` hasta recibir 429; sin esperar, ábrelo desde otra red (datos móviles).
La segunda debe responder 200. El límite en memoria es por instancia y el de Redis es común.

**Cabeceras:** `curl -s -D - -o /dev/null https://<sitio>/health/live` debe mostrar
`Strict-Transport-Security`, `X-Content-Type-Options`, `X-Frame-Options` y `Referrer-Policy`.

## 3. CDN de imágenes

Hoy la app pide `/v1/discovery/media/{id}` a la API, y la API lee el archivo de un contenedor privado
de Azure Blob. La dirección de cada imagen nueva se forma con `MediaStorage__PublicBaseUrl`. El CDN
se coloca delante de esa ruta: Blob sigue privado, la moderación y las retiradas se siguen
decidiendo en la API y la app no cambia.

| Opción | Costo | A favor | En contra |
|---|---|---|---|
| Cloudflare (Worker en `infra/cdn-cloudflare/`) | Plan gratuito, sujeto a sus límites | El dominio ya está en Cloudflare | No es el CDN de Azure |
| Azure Front Door Standard | Cuota base de unos 35 USD al mes más consumo | Misma nube que la API | Un foro de Microsoft informa que se bloquea en cuentas de prueba y de estudiante; no se ha comprobado en esta suscripción |

Si la evaluación exige el CDN de la misma nube, confírmalo con quien evalúa antes de elegir.
`infra/terraform/cdn.tf` **no sirve tal como está:** escribe variables `Media__*` que el código no
lee (lee `MediaStorage__*`) y apunta a un contenedor que el código no usa.

### Activación con Cloudflare

1. Amplía el aviso de privacidad de la web: Cloudflare también entregará las fotos publicadas.
2. Despliega la API con el límite propio de imágenes. Sin él, los fallos de caché de muchas personas
   compartirían el cupo de 60 peticiones por minuto.
3. Publica el Worker: `cd infra/cdn-cloudflare` y `npx wrangler deploy`. Crea
   `media.nexolocalapp.com.mx`.
4. Pide dos veces la misma miniatura aprobada:
   `curl -s -D - -o /dev/null https://media.nexolocalapp.com.mx/v1/discovery/media/<id>/thumb`.
   Se espera 200 y que `X-Cdn-Cache` pase de `MISS` a `HIT`. Sin ese `HIT` no hay caché: no sigas.
5. En el App Service: `MediaStorage__SharedCache=true` y
   `MediaStorage__PublicBaseUrl=https://media.nexolocalapp.com.mx`. El sitio se reinicia.
6. Sube una foto de prueba y comprueba que su dirección empieza por el dominio `media.`.

**Alcance:** solo las imágenes procesadas desde el paso 5 salen por el CDN. Las anteriores conservan
su dirección y las sigue sirviendo la API; pasarlas requiere una migración de datos que no existe.

**Retiradas:** una imagen retirada puede seguir en el CDN hasta 5 minutos, y después hasta otros 5
en la caché del cliente. La app además guarda en el teléfono las fotos que ya mostró.

**Reversión:** devuelve `MediaStorage__PublicBaseUrl` a la dirección anterior y
`SharedCache=false`. **No borres el Worker:** las fotos creadas mientras estuvo activo lo usan.

Los adjuntos del chat cifrado no pasan por el CDN.

## 4. Despliegue con OIDC

1. En Azure Cloud Shell (Bash), sube `infra/scripts/oidc-despliegue.sh` y ejecuta
   `bash oidc-despliegue.sh <nombre-del-app-service>`.
2. En GitHub, **Settings → Environments → produccion → Environment variables**, crea las variables
   que imprime. `AZURE_DEPLOY_OIDC=true` al final.
3. El workflow con OIDC debe estar en `main`. Lanza **Deploy Azure** y comprueba que se ejecuta
   `Desplegar con OIDC` y se omite el paso del perfil.
4. Solo después de un despliegue correcto: borra el secreto `AZURE_BACKAPP_PUBLISH_PROFILE` y
   desactiva en el App Service las credenciales de publicación con autenticación básica de SCM.

**Reversión** (antes del paso 4): borra `AZURE_DEPLOY_OIDC` y vuelve a desplegar.

## 5. Alertas y presupuesto

1. App Service → **Supervisión → Health check**: actívalo con `/health/ready`. El sitio se reinicia.
2. En Cloud Shell: `bash alertas.sh <nombre-del-app-service> <correo>`. Las reglas de métricas
   pueden tener costo.
3. Prueba el grupo de acciones desde el portal para confirmar que llega el correo.
4. **Cost Management → Budgets:** presupuesto mensual con avisos al 50 % y al 80 %. El plan B1 con
   2 instancias cuesta unos 26 USD al mes según el portal; compáralo con el crédito restante.

### Errores 502 observados

La causa no está determinada. En el App Service revisa **Diagnose and solve problems →
Availability and Performance**, la métrica `Http5xx` **separada por instancia** alrededor de la hora
del fallo y los reinicios. Anota hora e instancia antes de cambiar nada.

## 6. Protecciones móviles

| Protección | Estado | Motivo |
|---|---|---|
| Análisis estático (mobsfscan) | Añadido al pipeline de la app | Sin costo ni cambios en la app |
| Fijación de certificados | No implementada | La app usa certificados que administra el proveedor de la nube; si cambian de autoridad, las versiones instaladas dejan de conectarse hasta actualizarse. Requiere un plan de rotación |
| Play Integrity | No implementada | Requiere proyecto en Google Cloud, verificación en la API y probar con la app instalada desde Play |
| Detección de root | No implementada | Se puede evadir y exige una biblioteca de terceros |
| Análisis dinámico del APK | Pendiente | Necesita un dispositivo o emulador |
