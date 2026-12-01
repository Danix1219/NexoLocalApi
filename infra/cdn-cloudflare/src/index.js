// CDN de las imagenes publicadas. Solo deja pasar la lectura de imagenes hacia la API y
// guarda la respuesta en la red de Cloudflare el tiempo que la propia API permita.
const IMAGEN = /^\/v1\/discovery\/media\/[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}(\/thumb)?$/;
// Igual que el max-age de la API: lo que puede tardar en dejar de verse una imagen retirada.
const SEGUNDOS = 300;

export function destino(request, origen) {
  const url = new URL(request.url);
  if (request.method !== 'GET' && request.method !== 'HEAD') return null;
  if (!IMAGEN.test(url.pathname)) return null;
  // Sin parametros: no cambian la imagen y permitirian saltarse la cache a voluntad.
  return new URL(url.pathname, origen).toString();
}

export default {
  async fetch(request, env) {
    const url = destino(request, env.ORIGEN);
    if (url === null) return new Response(null, { status: 404, headers: { 'Cache-Control': 'no-store' } });

    // No se reenvia ninguna cabecera de quien pide: las imagenes publicadas no llevan sesion.
    const respuesta = await fetch(url, {
      method: request.method,
      redirect: 'manual',
      cf: { cacheEverything: true, cacheTtlByStatus: { '200': SEGUNDOS, '201-599': 0 } },
    });

    const cabeceras = new Headers();
    for (const nombre of ['content-type', 'content-length', 'etag']) {
      const valor = respuesta.headers.get(nombre);
      if (valor !== null) cabeceras.set(nombre, valor);
    }
    cabeceras.set('Cache-Control', respuesta.status === 200 ? `public, max-age=${SEGUNDOS}` : 'no-store');
    cabeceras.set('X-Content-Type-Options', 'nosniff');
    cabeceras.set('Strict-Transport-Security', 'max-age=31536000');
    cabeceras.set('X-Cdn-Cache', respuesta.headers.get('cf-cache-status') ?? 'NONE');
    return new Response(respuesta.body, { status: respuesta.status, headers: cabeceras });
  },
};
