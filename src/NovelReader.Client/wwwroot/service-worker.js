const CACHE = 'wnor-shell-v1';
const SHELL = [
    '/',
    '/css/app.css',
    '/js/app.js',
    '/js/offline-db.js',
    '/manifest.webmanifest',
    '/offline.html',
    '/icons/icon.svg',
    '/icons/icon-192.png',
    '/icons/icon-512.png'
];

self.addEventListener('install', function (event) {
    event.waitUntil(
        caches.open(CACHE).then(function (cache) {
            return cache.addAll(SHELL);
        }).then(function () {
            return self.skipWaiting();
        })
    );
});

self.addEventListener('activate', function (event) {
    event.waitUntil(
        caches.keys().then(function (keys) {
            return Promise.all(keys.filter(function (key) {
                return key !== CACHE;
            }).map(function (key) {
                return caches.delete(key);
            }));
        }).then(function () {
            return self.clients.claim();
        })
    );
});

self.addEventListener('fetch', function (event) {
    if (event.request.method !== 'GET') {
        return;
    }

    var url = new URL(event.request.url);
    if (url.origin !== self.location.origin || url.pathname.startsWith('/api/')) {
        return;
    }

    event.respondWith((async function () {
        const cache = await caches.open(CACHE);
        try {
            const response = await fetch(event.request);
            if (response.ok) {
                cache.put(event.request, response.clone());
            }
            return response;
        } catch (err) {
            const cached = await cache.match(event.request);
            if (cached) {
                return cached;
            }
            if (event.request.mode === 'navigate') {
                return (await cache.match('/offline.html')) || (await cache.match('/'));
            }
            throw err;
        }
    })());
});
