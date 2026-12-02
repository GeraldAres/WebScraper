const CACHE = 'wnor-shell-v2';
const SHELL = [
    '/',
    '/css/app.css',
    '/js/app.js',
    '/js/offline-db.js',
    '/js/local-import.js',
    '/js/app.js',
    '/_framework/blazor.web.js',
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
                return (await cache.match('/')) || (await cache.match('/offline.html'));
            }
            throw err;
        }
    })());
});

self.addEventListener('message', function (event) {
    if (event.data?.type !== 'CACHE_RESOURCES' || !Array.isArray(event.data.urls)) {
        return;
    }

    event.waitUntil((async function () {
        const cache = await caches.open(CACHE);
        await Promise.all(event.data.urls.map(async function (value) {
            try {
                const url = new URL(value, self.location.origin);
                if (url.origin === self.location.origin) {
                    const response = await fetch(url.toString());
                    if (response.ok) {
                        await cache.put(url.toString(), response.clone());
                    }
                }
            } catch (err) {
            }
        }));
    })());
});
