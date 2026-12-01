// node --test infra/cdn-cloudflare/test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import worker, { destino } from './src/index.js';

const ORIGEN = 'https://api.example';
const ID = '019c1f2a-7b3c-7d4e-8f50-1a2b3c4d5e6f';
const pide = (ruta, init) => new Request('https://media.example' + ruta, init);

test('solo las imagenes publicadas llegan a la API', () => {
  assert.equal(destino(pide(`/v1/discovery/media/${ID}`), ORIGEN), `${ORIGEN}/v1/discovery/media/${ID}`);
  assert.equal(destino(pide(`/v1/discovery/media/${ID}/thumb`), ORIGEN), `${ORIGEN}/v1/discovery/media/${ID}/thumb`);
  for (const ruta of ['/', '/v1/identity/me', '/v1/discovery/media/otra', `/v1/discovery/media/${ID}/original`,
    `/v1/discovery/media/${ID}/..%2f..%2fidentity/me`, '/v1/discovery/uploads/' + ID]) {
    assert.equal(destino(pide(ruta), ORIGEN), null, ruta);
  }
});

test('no admite escrituras y descarta los parametros', () => {
  assert.equal(destino(pide(`/v1/discovery/media/${ID}`, { method: 'POST' }), ORIGEN), null);
  assert.equal(destino(pide(`/v1/discovery/media/${ID}?n=1`), ORIGEN), `${ORIGEN}/v1/discovery/media/${ID}`);
});

test('no reenvia la sesion ni deja en cache los errores', async () => {
  const original = globalThis.fetch;
  let visto;
  try {
    globalThis.fetch = async (url, init) => {
      visto = { url, init };
      return new Response('x', { status: 404, headers: { 'set-cookie': 'a=1' } });
    };
    const respuesta = await worker.fetch(
      pide(`/v1/discovery/media/${ID}`, { headers: { authorization: 'Bearer x', cookie: 'b=2' } }), { ORIGEN });
    assert.equal(visto.init.headers, undefined);
    assert.equal(respuesta.status, 404);
    assert.equal(respuesta.headers.get('cache-control'), 'no-store');
    assert.equal(respuesta.headers.get('set-cookie'), null);

    globalThis.fetch = async () => new Response('img', { status: 200, headers: { 'content-type': 'image/webp' } });
    const bien = await worker.fetch(pide(`/v1/discovery/media/${ID}`), { ORIGEN });
    assert.equal(bien.headers.get('cache-control'), 'public, max-age=300');
    assert.equal(bien.headers.get('content-type'), 'image/webp');
  } finally {
    globalThis.fetch = original;
  }
});
