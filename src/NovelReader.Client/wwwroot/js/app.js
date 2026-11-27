window.novelReader = {
    theme: {
        get: function () {
            try {
                return localStorage.getItem('wnor-theme');
            } catch {
                return null;
            }
        },
        set: function (value) {
            try {
                localStorage.setItem('wnor-theme', value);
            } catch {
            }
            var dark = value === 'dark' || (value !== 'light' && window.matchMedia('(prefers-color-scheme: dark)').matches);
            document.documentElement.classList.toggle('dark', dark);
        }
    },
    network: {
        _handler: null,
        isOnline: function () {
            return navigator.onLine;
        },
        subscribe: function (dotnetRef) {
            this.unsubscribe();
            this._handler = function () {
                dotnetRef.invokeMethodAsync('OnNetworkChange', navigator.onLine);
            };
            window.addEventListener('online', this._handler);
            window.addEventListener('offline', this._handler);
            return navigator.onLine;
        },
        unsubscribe: function () {
            if (!this._handler) {
                return;
            }
            window.removeEventListener('online', this._handler);
            window.removeEventListener('offline', this._handler);
            this._handler = null;
        }
    }
};

if ('serviceWorker' in navigator) {
    window.addEventListener('load', function () {
        navigator.serviceWorker.register('/service-worker.js')
            .then(function (registration) {
                var urls = performance.getEntriesByType('resource')
                    .map(function (entry) { return entry.name; })
                    .filter(function (name) {
                        try {
                            return new URL(name, window.location.origin).origin === window.location.origin;
                        } catch {
                            return false;
                        }
                    });
                navigator.serviceWorker.ready.then(function () {
                    (registration.active || navigator.serviceWorker.controller)?.postMessage({
                        type: 'CACHE_RESOURCES',
                        urls: urls
                    });
                });
            })
            .catch(function () {
            });
    });
}
