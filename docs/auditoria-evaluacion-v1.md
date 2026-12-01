# Auditoría de evaluación v1 — Backend

Fuente de las preguntas: **Prompts para evaluar v1** (16/nov/2026). Auditoría del 2026-12-01 sobre `develop`
(API `256cd18`, app `a8ed647`). Cada dato se obtuvo ejecutando o leyendo el código; lo que no se pudo
comprobar dice **No verificado**. Redactada con asistencia de Claude Code; revisión humana pendiente.

## Resultados

| # | Pregunta | Respuesta |
|---|---|---|
| 1 | Nube | **Microsoft Azure**. |
| 2 | ¿Se despliega en la nube? | **Sí.** La API publicada responde en Azure App Service y declara versión `0.5.0+d6a215e` (rama `main`, 28/nov), con las mismas 94 operaciones que `develop`. `develop` va 3 commits por delante (incluye la versión de términos de NEX-84). Durante la auditoría hubo fallos aislados (502 en `/health/ready` y `/openapi`, y una conexión sin respuesta); causa **no determinada**. |
| 3 | Servicios externos fuera de Azure | MongoDB Atlas (datos); Redis administrado (según `Memoria.md`, Upstash; proveedor **no verificado** en la consola); Firebase Cloud Messaging; correo SMTP (documentado: Gmail); Photon/Komoot (geocodificación). La app además usa teselas de Esri ArcGIS y OpenStreetMap y abre Google Maps. La web usa Cloudflare. |
| 4 | Nivel de seguridad DevSecOps | **8 de 16 controles (50 %)** antes de los parches; **9.5 de 16 (59 %)** con ellos integrados y desplegados. Rúbrica propia (anexo A), no es una certificación. |
| 5 | ¿Vulnerabilidades críticas? | **Las herramientas no encontraron ninguna:** NuGet 0 paquetes vulnerables, gitleaks 0 secretos en 77 commits, Semgrep sin hallazgos en el código (1 de configuración de Dependabot, corregido), Trivy sin hallazgos en el código versionado (los 2 que reporta están en `artifacts/`, fuera de Git). Debilidades no críticas: sin cabeceras de seguridad (corregido), IP del cliente tras el proxy (corregido; efecto en producción **no verificado**). No hubo pentest ni DAST autenticado. |
| 6 | Herramientas DevSecOps en CI | gitleaks; Semgrep (OWASP Top 10 y C#, bloquea ERROR); Trivy config sobre Terraform (**informa, no bloquea**); `dotnet list package --vulnerable`; `dotnet format`; `terraform fmt/validate`; NetArchTest; xUnit unitarias, integración y seguridad; puerta de calidad; Dependabot (acciones); validadores SDD y de flujo. **Solo `SDD / docs` y `Git / flow` son obligatorios para integrar**: el pipeline DevSecOps no bloquea la fusión y se exigen 0 aprobaciones. |
| 7 | Herramientas DevSecOps en CD | Entorno `produccion`; perfil de publicación como secreto (**no** OIDC); sondas `/health/ready` (6 respuestas 200); OWASP ZAP *baseline* pasivo **solo contra `/health/live`**; etiqueta de versión. `infra.yml` (Terraform) sí usa OIDC. |
| 8 | Endpoints | **94 operaciones de negocio** (método + ruta): Discovery 37, Engagement 38, Identity 17, `/connect/token` 1, asistente 1. Aparte: hub `/hubs/chat`, 2 sondas, OpenAPI y Scalar. Inventario tomado de la API en ejecución. |
| 9 | Endpoints sin al menos una spec | Sin ficha en `specs/endpoints`: **2**, `GET /v1/discovery/media/{id}` y `/thumb` (solo aparecían en tareas de nv-05). **Corregido** con `specs/endpoints/14-imagenes-cdn/get-media-id.md`. |
| 10 | Agentes de IA | **2 declarados:** Codex y Claude Code (`AGENTS.md`, `CLAUDE.md`, `docs/herramientas-ia.md`). |
| 11 | Skills | **0 versionados en el repositorio.** La auditoría v2 declara 5 instalados a nivel de usuario (`code-review`, `security-review`, `ui-ux-pro-max`, `playwright-cli`, `graphify`); **no verificable** desde el repositorio. |
| 12 | ¿Memoria.md? | **Sí**, en la raíz. |
| 13 | Pruebas unitarias | **196 aprobadas** (Common 48, Discovery 90, Engagement 54, Identity 4). Además 7 de arquitectura. |
| 14 | Pruebas de seguridad | **131 aprobadas** antes; **142** con los 11 casos añadidos. Usan HTTP, MongoDB y Redis reales (Testcontainers). |
| 15 | Pruebas de integración | **63 aprobadas** (`Nexo.Integration`): persistencia con MongoDB real. No llaman rutas HTTP; los recorridos HTTP están en la suite de seguridad. |
| 16 | Endpoints sin pruebas | Antes: **23** sin ninguna petición HTTP en la suite de seguridad; **75** sin prueba unitaria y **69** sin prueba de integración del método que atiende la ruta; **11** sin ninguna de las tres; ninguno con las tres. Detalle en el anexo B. Con los parches, **toda ruta protegida** tiene al menos la comprobación de 401 sin sesión; solo `GET /v1/discovery/feed`, `GET /v1/discovery/media/{id}/thumb` y `GET /v1/identity/profiles/{id}` (públicas) siguen sin petición HTTP. Esa comprobación no prueba su funcionamiento ni el aislamiento entre cuentas. |
| 17 | Otras pruebas | Arquitectura (NetArchTest, con caso negativo), integridad SDD, flujo y trazabilidad de PR, sondas de salud y ZAP *baseline* en el despliegue. Hay scripts de sonda (`probe_endpoints.py`, `check_content_safety.ps1`) que **no** se ejecutaron. No se encontraron pruebas de carga ni de rendimiento. |
| 18 | Instancias en la nube | **2 instancias activas** en plan B1 (máximo 3), según la captura del portal de Azure aportada el 2026-12-01 (*Escalar horizontalmente*). No se comprobó la salud de cada instancia por separado. `infra.yml` crea aparte un entorno efímero de 1 instancia F1. |
| 19 | Dónde se aplica caché | API: `Cache-Control` (catálogo `public, max-age=3600`, opiniones `public, max-age=60`, imágenes `private, max-age=300`, datos privados `no-store`), ETag en catálogo y perfil, memoria para geocodificación (15 min) y para la intención de búsqueda, y Redis. App: copia local cifrada en SQLite, fotos y adjuntos cifrados en archivos, y memoria. |
| 20 | ¿Redis? | **Sí:** revocación de sesiones, idempotencia, límites compartidos, tickets y *backplane* de SignalR (o Azure SignalR si está configurado). |
| 21 | ¿Logout? | **Sí**, `POST /v1/identity/logout`: revoca la sesión y anula el token de acceso. |
| 22 | Protocolos MCP | **Ninguno en el producto ni en los repositorios** (no hay `.mcp.json`). Durante el desarrollo con Claude Code se usaron conectores MCP externos, por ejemplo el de Atlassian para Jira y Confluence. |
| 23 | Bases de datos | MongoDB (Atlas), 3 bases (identidad, descubrimiento, interacción), y Redis como apoyo. |
| 24 | ¿NoSQL? | **Sí:** MongoDB (documental) y Redis (clave-valor). |
| 25 | ¿Load Balancer? | Sí: el *front end* de App Service reparte entre las 2 instancias del plan (ver 18). **El reparto no se midió.** |
| 26 | ¿Terraform u otra IaC? | **Terraform** (`infra/terraform`, `infra.yml`). `terraform validate` corre en CI. No se comprobó que producción se haya creado con él; `docs/infraestructura.md` dice que se creó a mano. |
| 27 | ¿SSL? | **Sí, comprobado:** TLS 1.2 y 1.3; TLS 1.1 rechazado; HTTP responde 301 a HTTPS; certificado `*.azurewebsites.net` vigente hasta 26/feb/2027. |
| 28 | ¿API o microservicios? | **API en monolito modular** (Identity, Discovery, Engagement, Screens), con fronteras probadas y outbox. |
| 29 | ¿Imágenes en CDN? | **No hay CDN en el camino de la imagen:** la API la lee de Azure Blob Storage privado y la entrega ella. Front Door está definido en Terraform, apagado por defecto. La auditoría v2 afirma que el profesor aceptó Blob como cumplimiento; esa aceptación **no está verificada**. |
| 30 | ¿Observabilidad? | Antes: **el código no enviaba telemetría** (paquete de Azure Monitor declarado y sin usar). Sí hay sondas `/health/live` y `/health/ready`. **Corregido:** se activa Azure Monitor cuando existe `APPLICATIONINSIGHTS_CONNECTION_STRING`. Que Application Insights reciba datos o que App Service tenga autoinstrumentación: **no verificado**. No hay alertas definidas. |
| 31 | ¿JWT con Redis? | **Sí:** lista de revocación por `jti` consultada en cada petición autenticada, con respaldo con TTL en MongoDB. |
| 32 | Caching, Rate limit, Middleware, Pagination, Indexing, JSON serializers, Compression | **Todos presentes:** Cache-Control/ETag; limitador de ASP.NET y compartido en Redis; middlewares propios; cursores; índices (al menos 45 con nombre propio, incluidos únicos y TTL); `System.Text.Json` con contexto propio; Brotli/Gzip (**comprobado en producción**: `Content-Encoding: br`). |
| 33 | ¿Versionamiento? | **Sí:** rutas `/v1`, SemVer en `VERSION` verificado en CI, etiquetas `api-vX.Y.Z` y ramas `release/*`. |

## Actualización posterior del 2026-12-01

| Tema | Comprobado |
|---|---|
| NEX-85 | Integrado en `develop` (API #46, app #43). |
| Producción | Declara `0.6.0+3ec5ea2` y `/health/ready` respondió 200 en 6 de 6 peticiones. **Aún no incluye NEX-85:** no envía las cabeceras nuevas. La respuesta 2 describe la versión consultada antes. |
| Instancias | 2 activas en B1 (captura del portal). Reemplaza el «no verificado» y la diferencia con la auditoría v2 sobre este punto. |
| Entornos de GitHub | Al revisarlos no tenían reglas. Después se protegieron `produccion` y `production` (solo `main`, con revisor); `staging` y `firma` siguen sin reglas. |
| Checks obligatorios | `main` y `develop` de ambos repositorios exigen ya el check final del pipeline, además de `SDD / docs` y `Git / flow`, con 0 aprobaciones. Reemplaza lo dicho en la respuesta 6. |
| CDN de Cloudflare (NEX-86) | Worker publicado; falta comprobar la caché con una imagen real y activarlo en la API. La respuesta 29 sigue vigente: las imágenes de la app aún no pasan por una CDN. |
| CDN de Terraform | `cdn.tf` escribe variables `Media__*` que el código no lee: no funcionaría tal como está. |

Pasos pendientes de activación: [activacion-nube.md](activacion-nube.md).

## Despliegue 0.6.1 y activación en la nube (2026-12-01, tarde)

La 0.6.1 (NEX-85 y NEX-86) llegó a `main` por `release/0.6.1` (#50) y se desplegó; develop se volvió a alinear con main (#55).

| Tema | Comprobado |
|---|---|
| Despliegue | Por **OIDC** con identidad administrada (paso «Desplegar con OIDC»; el del perfil se omitió). El primer intento falló: GitHub envió el *subject* con IDs (`repo:Danix1219@172644279/NexoLocalApi@1443585638:environment:produccion`) y solo existía el de nombres. Se agregó la segunda credencial y `oidc-despliegue.sh` crea ya las dos (#54). |
| Aprobación | El entorno `produccion` pide revisor y solo admite `main`; los administradores pueden saltarse la regla (decisión del equipo, queda registrado). |
| DAST | OWASP ZAP baseline pasó en el despliegue; etiqueta `api-v0.6.1`. |
| Cabeceras | `Strict-Transport-Security`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`. |
| Límite de peticiones | Ráfaga de 200 peticiones a `/v1/discovery/categories`: 131 respuestas 429. |
| CDN de Cloudflare | Activado: `MediaStorage__PublicBaseUrl=https://media.nexolocalapp.com.mx` y `SharedCache=true`. Una miniatura real respondió 200 con `X-Cdn-Cache: MISS` y después `HIT`. Las imágenes anteriores conservan su dirección. |
| Salud | Health check del App Service en `/health/ready`. |
| Alertas | Grupo `ag-nexo-avisos` con correo verificado y prueba recibida; 5 reglas: 5xx, lentitud, salud, CPU y memoria. `alertas.sh` leía el plan con `appServicePlanId` (vacío); corregido a `serverFarmId`. |
| Costos | Presupuesto mensual de 30 USD con avisos al 50 % y 80 %. Application Insights: límite diario 0.1 GB y retención de 30 días. |
| Telemetría · URL con `access_token` | Sin resultados. |
| Telemetría · IP de clientes | Enmascarada: `0.0.0.0` e IPv6 `::`. |
| Telemetría · correos | **Cerrado en la 0.6.2.** La consulta encontró que OpenIddict registraba en nivel Information el `username` (correo) de cada `POST /connect/token`. La variable `Logging__LogLevel__OpenIddict` del App Service no lo cortó; el filtro se puso en el código (`Program.cs`, #56) y se desplegó en la 0.6.2 (#57). Comprobado: dos inicios de sesión posteriores registrados con código 200 y la consulta de correos sin resultados. Los registros anteriores caducan con la retención de 30 días. |
| Telemetría duplicada | Conviven el agente automático (`ApplicationInsightsAgent_EXTENSION_VERSION=~3`) y Azure Monitor del código: cada evento llega dos veces. |

## Parches de esta auditoría (NEX-85; integrados en develop, pendientes de desplegar)

- Cabeceras de seguridad en toda respuesta (`Edge.cs`).
- IP real detrás del proxy de App Service, solo la última entrada y sin procesarla dos veces.
- Azure Monitor cuando hay cadena de Application Insights.
- `BordeTests.cs`: toda ruta protegida responde 401 sin sesión y la lista de rutas públicas es explícita (11 casos).
- Ficha de las rutas de imágenes y espera de 7 días en Dependabot.
- Resultado local: 408 pruebas aprobadas, formato sin cambios, 0 paquetes vulnerables y Semgrep sin hallazgos.

## Pendiente (requiere decisión, costo o acceso)

- Exigir al menos 1 aprobación en los PR (hoy 0; el pipeline ya es obligatorio).
- Retirar el agente automático de Application Insights para que la telemetría no llegue duplicada.
- Revisar las peticiones sin respuesta ocasionales (cerca de 1 de cada 12 a `/health/ready` el 2026-12-01).
- Probar desde otra red que el límite distingue direcciones (desde la misma red ya responde 429).
- Borrar el secreto `AZURE_BACKAPP_PUBLISH_PROFILE` y desactivar la autenticación básica de SCM (OIDC ya funcionó).
- Revisar en el portal de Azure la causa de los 502 observados.
- Poner `LANDING_URL=https://nexolocalapp.com.mx` en las variables del repositorio y las URL nuevas en Play Console.
- DAST sobre rutas reales; SBOM y firma de artefactos; WAF.
- Decidir *pinning* y Play Integrity, y el proveedor de CDN. El análisis estático móvil (mobsfscan) se prepara aparte.
- Pruebas funcionales y de aislamiento para las rutas del anexo B; recorrido en teléfono físico.

## Diferencias con la auditoría v2

| Tema | La auditoría v2 dice | Comprobado ahora |
|---|---|---|
| Instancias | 2 en B1 | Confirmado después con una captura del portal (2 activas) |
| Observabilidad | Application Insights configurado | El código no enviaba telemetría |
| Fichas de rutas | Todas tienen ficha | Faltaban 2 (imágenes) |
| Rutas consumidas por la app | Cerca de 70 | 90 |
| Controles obligatorios | No lo menciona | Solo SDD y flujo bloquean la integración |
| Avisos legales | No lo menciona | Había un segundo aviso publicado en GitHub Pages |

## Anexo A · Rúbrica DevSecOps (propia)

1 = cumple, 0.5 = parcial, 0 = no.

| Control | Antes | Con parches |
|---|---|---|
| Secretos en CI | 1 | 1 |
| Análisis estático en CI | 1 | 1 |
| Dependencias vulnerables en CI | 1 | 1 |
| Escaneo de IaC (no bloquea) | 0.5 | 0.5 |
| DAST (pasivo, solo sonda) | 0.5 | 0.5 |
| Pruebas de seguridad en CI | 1 | 1 |
| Controles obligatorios para integrar (solo SDD y flujo) | 0.5 | 0.5 |
| Revisión humana obligatoria | 0 | 0 |
| Acciones fijadas y permisos mínimos | 1 | 1 |
| Gestión de secretos (Key Vault solo para domicilios) | 0.5 | 0.5 |
| Despliegue sin credencial estática | 0 | 0 |
| TLS | 1 | 1 |
| Cabeceras de seguridad | 0 | 1 |
| Observabilidad y alertas (sin alertas) | 0 | 0.5 |
| SBOM y firma de artefactos | 0 | 0 |
| WAF o pentest | 0 | 0 |
| **Total de 16** | **8** | **9.5** |

## Anexo B · Endpoints a los que les falta algún tipo de prueba (antes de los parches)

Método: *Unitaria* e *Integración* indican si esa suite ejecuta el método que atiende la ruta (cobertura de
coverlet); no miden las rutas HTTP. *Seguridad* indica si la suite envió una petición HTTP a la ruta
(registrado con una copia instrumentada). «—»: no se pudo relacionar con un método. Una ruta pública no necesita caso 401/403.

| Endpoint | Unitaria | Integración | Seguridad (HTTP) |
|---|---|---|---|
| `DELETE /v1/discovery/requests/{id}` | **No** | **No** | **No** |
| `DELETE /v1/discovery/saved/{id}/{id}` | **No** | **No** | **No** |
| `DELETE /v1/discovery/uploads/{id}` | **No** | Sí | Sí, sin caso 401/403 |
| `DELETE /v1/discovery/works/{id}` | **No** | **No** | Sí, con 401/403 |
| `DELETE /v1/discovery/works/{id}/recommend` | **No** | **No** | Sí, con 401/403 |
| `DELETE /v1/engagement/chat-keys/conversations/{id}/messages/{id}` | **No** | Sí | **No** |
| `DELETE /v1/engagement/chat-keys/devices/{id}` | **No** | **No** | **No** |
| `DELETE /v1/engagement/requests/{id}/interest` | **No** | **No** | Sí, sin caso 401/403 |
| `DELETE /v1/identity/devices/{id}` | **No** | **No** | Sí, con 401/403 |
| `DELETE /v1/identity/me/deletion` | **No** | **No** | Sí, con 401/403 |
| `DELETE /v1/identity/me/profile-share` | **No** | Sí | **No** |
| `GET /v1/discovery/categories` | **No** | Sí | Sí, sin caso 401/403 |
| `GET /v1/discovery/feed` | Sí | **No** | **No** |
| `GET /v1/discovery/map/nearby` | Sí | **No** | Sí, con 401/403 |
| `GET /v1/discovery/me/cover` | **No** | Sí | Sí, sin caso 401/403 |
| `GET /v1/discovery/me/location` | **No** | Sí | Sí, con 401/403 |
| `GET /v1/discovery/media/{id}` | **No** | Sí | Sí, sin caso 401/403 |
| `GET /v1/discovery/media/{id}/thumb` | **No** | Sí | **No** |
| `GET /v1/discovery/places/reverse` | Sí | **No** | Sí, sin caso 401/403 |
| `GET /v1/discovery/places/search` | Sí | **No** | Sí, sin caso 401/403 |
| `GET /v1/discovery/providers/compare` | **No** | **No** | Sí, con 401/403 |
| `GET /v1/discovery/providers/me` | **No** | **No** | Sí, con 401/403 |
| `GET /v1/discovery/providers/{id}` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/discovery/providers/{id}/works` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/discovery/requests/mine` | Sí | **No** | Sí, con 401/403 |
| `GET /v1/discovery/requests/opportunities` | **No** | **No** | Sí, con 401/403 |
| `GET /v1/discovery/saved` | **No** | Sí | Sí, sin caso 401/403 |
| `GET /v1/discovery/search/providers` | Sí | **No** | Sí, sin caso 401/403 |
| `GET /v1/discovery/search/suggest` | Sí | **No** | Sí, sin caso 401/403 |
| `GET /v1/discovery/uploads/{id}` | **No** | Sí | Sí, sin caso 401/403 |
| `GET /v1/engagement/chat-keys/conversations/{id}/attachments/{id}` | **No** | Sí | **No** |
| `GET /v1/engagement/chat-keys/conversations/{id}/devices` | **No** | **No** | **No** |
| `GET /v1/engagement/chat-keys/devices` | **No** | **No** | **No** |
| `GET /v1/engagement/conversations` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/engagement/conversations/{id}/messages` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/engagement/internal/orders/{id}/review-eligibility` | **No** | **No** | **No** |
| `GET /v1/engagement/notifications` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/engagement/orders` | **No** | **No** | Sí, con 401/403 |
| `GET /v1/engagement/orders/{id}` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/engagement/providers/{id}/reviews` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/engagement/requests/{id}/interested` | **No** | **No** | Sí, sin caso 401/403 |
| `GET /v1/identity/me` | **No** | **No** | Sí, con 401/403 |
| `GET /v1/identity/profiles/{id}` | **No** | Sí | **No** |
| `PATCH /v1/discovery/providers/me/{id}` | **No** | **No** | Sí, con 401/403 |
| `PATCH /v1/discovery/requests/{id}` | Sí | **No** | Sí, sin caso 401/403 |
| `PATCH /v1/discovery/works/{id}` | Sí | **No** | Sí, con 401/403 |
| `PATCH /v1/engagement/chat-keys/conversations/{id}/messages/{id}` | **No** | Sí | **No** |
| `PATCH /v1/identity/me` | **No** | **No** | Sí, con 401/403 |
| `POST /connect/token` | **No** | Sí | Sí, con 401/403 |
| `POST /v1/assist/draft` | Sí | **No** | Sí, con 401/403 |
| `POST /v1/discovery/providers` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/discovery/requests` | Sí | **No** | Sí, con 401/403 |
| `POST /v1/discovery/requests/{id}/close` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/discovery/saved/{id}/{id}` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/discovery/uploads` | **No** | Sí | Sí, con 401/403 |
| `POST /v1/discovery/uploads/{id}/complete` | **No** | Sí | Sí, sin caso 401/403 |
| `POST /v1/discovery/works` | Sí | **No** | Sí, con 401/403 |
| `POST /v1/discovery/works/{id}/recommend` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/engagement/chat-keys/conversations/{id}/devices/{id}/claim` | **No** | **No** | **No** |
| `POST /v1/engagement/chat-keys/conversations/{id}/enable` | **No** | Sí | **No** |
| `POST /v1/engagement/chat-keys/conversations/{id}/messages` | **No** | Sí | **No** |
| `POST /v1/engagement/chat-keys/devices/{id}/claim` | **No** | **No** | **No** |
| `POST /v1/engagement/contacts/phone` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/engagement/conversations` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/engagement/conversations/{id}/block` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/engagement/conversations/{id}/delivered` | **No** | **No** | **No** |
| `POST /v1/engagement/conversations/{id}/messages` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/engagement/conversations/{id}/read` | **No** | **No** | Sí, sin caso 401/403 |
| `POST /v1/engagement/hubs/chat/ticket` | — | — | Sí, sin caso 401/403 |
| `POST /v1/engagement/notifications/read` | **No** | **No** | Sí, sin caso 401/403 |
| `POST /v1/engagement/orders` | Sí | **No** | Sí, sin caso 401/403 |
| `POST /v1/engagement/orders/{id}/accept` | Sí | **No** | Sí, sin caso 401/403 |
| `POST /v1/engagement/orders/{id}/cancel` | Sí | **No** | **No** |
| `POST /v1/engagement/orders/{id}/reject` | Sí | **No** | **No** |
| `POST /v1/engagement/orders/{id}/resolve` | Sí | **No** | Sí, sin caso 401/403 |
| `POST /v1/engagement/reports` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/engagement/requests/{id}/interest` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/engagement/reviews` | Sí | **No** | Sí, con 401/403 |
| `POST /v1/identity/accounts` | **No** | Sí | Sí, sin caso 401/403 |
| `POST /v1/identity/devices` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/identity/email/verification` | **No** | Sí | Sí, con 401/403 |
| `POST /v1/identity/email/verification/confirm` | **No** | **No** | Sí, sin caso 401/403 |
| `POST /v1/identity/logout` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/identity/me/deletion` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/identity/me/mode` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/identity/me/phone` | **No** | **No** | Sí, con 401/403 |
| `POST /v1/identity/me/profile-share` | **No** | Sí | **No** |
| `POST /v1/identity/password/forgot` | **No** | **No** | Sí, sin caso 401/403 |
| `POST /v1/identity/password/reset` | **No** | **No** | Sí, sin caso 401/403 |
| `PUT /v1/discovery/me/cover` | **No** | Sí | Sí, sin caso 401/403 |
| `PUT /v1/discovery/me/location` | **No** | Sí | Sí, con 401/403 |
| `PUT /v1/engagement/chat-keys/conversations/{id}/attachments/{id}` | **No** | Sí | Sí, sin caso 401/403 |
| `PUT /v1/engagement/chat-keys/devices` | **No** | **No** | **No** |
| `PUT /v1/engagement/orders/{id}/address` | **No** | **No** | **No** |
