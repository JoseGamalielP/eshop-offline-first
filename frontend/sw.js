const NOMBRE_CACHE = 'eshop-swr-v3'
const APP_SHELL = ['/', '/index.html', '/manifest.webmanifest', '/favicon.svg']

self.addEventListener('install', (evento) => {
  evento.waitUntil(
    caches.open(NOMBRE_CACHE)
      .then(async (cache) => {
        await cache.addAll(APP_SHELL)

        // Guarda también los archivos con hash que genera Vite (CSS y JS).
        // Así la interfaz conserva sus estilos después de recargar offline.
        const respuesta = await fetch('/index.html')
        const html = await respuesta.text()
        const recursos = [...html.matchAll(/(?:src|href)="([^"]+)"/g)]
          .map((coincidencia) => coincidencia[1])
          .filter((recurso) => recurso.startsWith('/'))

        await Promise.allSettled(recursos.map((recurso) => cache.add(recurso)))
      })
      .then(() => self.skipWaiting()),
  )
})

self.addEventListener('activate', (evento) => {
  evento.waitUntil(
    caches.keys()
      .then((nombresCache) => Promise.all(
        nombresCache
          .filter((nombreCache) => nombreCache !== NOMBRE_CACHE)
          .map((nombreCache) => caches.delete(nombreCache)),
      ))
      .then(() => self.clients.claim()),
  )
})

// STALE WHILE REVALIDATE (SWR)
self.addEventListener('fetch', (evento) => {
  // El Service Worker se encarga de los recursos del frontend.
  // La sincronización de productos permanece en catalogService.js.
  if (evento.request.method !== 'GET') {
    return
  }
  if (!evento.request.url.startsWith(self.location.origin)) return

  evento.respondWith(
    caches.match(evento.request).then((respuestaCache) => {
      // La red se consulta en paralelo para actualizar la caché.
      const respuestaRed = fetch(evento.request).then((respuesta) => {
        if (!respuesta || !respuesta.ok) return respuesta

        // El stream se clona porque la respuesta se consume dos veces.
        const respuestaParaCache = respuesta.clone()
        evento.waitUntil(
          caches.open(NOMBRE_CACHE).then((cache) =>
            cache.put(evento.request, respuestaParaCache),
          ),
        )

        return respuesta
      }).catch(() => null)

      // Devuelve la caché inmediatamente; si no existe, espera la red.
      return respuestaCache || respuestaRed.then((respuesta) => {
        if (respuesta) return respuesta

        if (evento.request.mode === 'navigate') {
          return caches.match('/index.html').then((indexResponse) =>
            indexResponse || new Response('Aplicación no disponible sin conexión', {
              status: 503,
              statusText: 'Offline Unavailable',
            }),
          )
        }

        return new Response('Recurso no disponible sin conexión', {
          status: 503,
          statusText: 'Offline Unavailable',
        })
      })
    }),
  )
})
