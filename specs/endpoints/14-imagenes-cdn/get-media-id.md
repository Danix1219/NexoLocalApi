# Entrega de imágenes · `/v1/discovery/media/{id}`

| Campo | Valor |
|---|---|
| Módulo | Discovery (Media) |
| Quién | Público: no exige sesión |
| Spec SDD | nv-05, nv-14 |
| Rate limit | `media` |
| Relacionadas | [post-uploads](post-uploads.md), [post-uploads-id-complete](post-uploads-id-complete.md), [estado, borrado y portada](uploads-estado-borrar-y-portada.md) |

## Rutas

| Método | Ruta | Qué hace | Respuestas |
|---|---|---|---|
| GET | `/v1/discovery/media/{id}` | Entrega la imagen procesada (`image/webp`) leída del almacenamiento privado | 200, 404, 429, 503 |
| GET | `/v1/discovery/media/{id}/thumb` | Entrega su miniatura | 200, 404, 429, 503 |

## Reglas

- Solo se entrega una subida `approved` (procesada y moderada) cuyo dueño tenga la cuenta activa. En otro caso responde 404, sin distinguir el motivo.
- El estado se vuelve a comprobar después de leer el archivo: una retirada mientras se descarga no se entrega.
- El identificador no es adivinable, pero **quien tenga la dirección puede ver la imagen** sin iniciar sesión. No usar estas rutas para contenido privado: los adjuntos del chat cifrado tienen rutas autenticadas propias.
- `Cache-Control: private, max-age=300` cuando se entrega (`public, max-age=300` si `MediaStorage:SharedCache=true`, solo con una CDN delante) y `no-store` en el resto. `X-Content-Type-Options: nosniff`.
- La API sirve el archivo. La CDN es opcional y se coloca delante de estas rutas: ver [activación](../../../docs/activacion-nube.md).
