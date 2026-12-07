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
    account: {
        getSession: function () {
            try {
                return localStorage.getItem('novel-reader-supabase-session');
            } catch {
                return null;
            }
        },
        getConfig: function () {
            try {
                return localStorage.getItem('novel-reader-supabase-config');
            } catch {
                return null;
            }
        },
        setConfig: function (config) {
            localStorage.setItem('novel-reader-supabase-config', config);
        },
        setSession: function (session) {
            localStorage.setItem('novel-reader-supabase-session', session);
        },
        clearSession: function () {
            localStorage.removeItem('novel-reader-supabase-session');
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
    },
    reader: {
        _nextBinding: 1,
        _bindings: new Map(),
        _nextTouchBinding: 1,
        _touchBindings: new Map(),
        _nextScrollBinding: 1,
        _scrollBindings: new Map(),
        bindKeys: function (dotnetRef) {
            var id = this._nextBinding++;
            var handler = function (event) {
                if (!window.location.pathname.startsWith('/read/') && !window.location.pathname.startsWith('/reader/')) {
                    return;
                }
                var target = event.target;
                var editing = target instanceof HTMLElement
                    && (target.isContentEditable || target.closest('input, textarea, select, [contenteditable="true"]'));
                if (editing && event.key !== 'Escape') {
                    return;
                }
                if (!['ArrowLeft', 'ArrowRight', 'Escape', '/'].includes(event.key)) {
                    return;
                }
                if (event.key === 'ArrowLeft' || event.key === 'ArrowRight' || event.key === '/') {
                    event.preventDefault();
                }
                dotnetRef.invokeMethodAsync('OnReaderKey', event.key).catch(function (error) {
                    console.warn('Reader keyboard handler failed.', error);
                });
            };
            this._bindings.set(id, handler);
            document.addEventListener('keydown', handler);
            return id;
        },
        unbindKeys: function (id) {
            var handler = this._bindings.get(id);
            if (handler) {
                document.removeEventListener('keydown', handler);
                this._bindings.delete(id);
            }
        },
        isDesktop: function () {
            return window.matchMedia('(min-width: 1024px)').matches;
        },
        bindImageTouch: function (element, dotnetRef) {
            var id = this._nextTouchBinding++;
            var startX = null;
            var startY = null;
            var onStart = function (event) {
                var touch = event.changedTouches[0];
                startX = touch.clientX;
                startY = touch.clientY;
            };
            var onEnd = function (event) {
                if (startX === null || startY === null) {
                    return;
                }
                var touch = event.changedTouches[0];
                var deltaX = touch.clientX - startX;
                var deltaY = touch.clientY - startY;
                startX = null;
                startY = null;
                if (Math.abs(deltaX) > 48 && Math.abs(deltaX) > Math.abs(deltaY)) {
                    dotnetRef.invokeMethodAsync('OnImageSwipe', deltaX < 0 ? 'next' : 'previous')
                        .catch(function (error) {
                            console.warn('Image reader touch handler failed.', error);
                        });
                }
            };
            element.addEventListener('touchstart', onStart, { passive: true });
            element.addEventListener('touchend', onEnd, { passive: true });
            this._touchBindings.set(id, { element: element, onStart: onStart, onEnd: onEnd });
            return id;
        },
        unbindImageTouch: function (id) {
            var binding = this._touchBindings.get(id);
            if (binding) {
                binding.element.removeEventListener('touchstart', binding.onStart);
                binding.element.removeEventListener('touchend', binding.onEnd);
                this._touchBindings.delete(id);
            }
        },
        scrollImagePage: function (element, index) {
            var pages = element.querySelectorAll('img');
            if (pages[index]) {
                pages[index].scrollIntoView({ block: 'start' });
            }
        },
        getSavedScrollPosition: function (key) {
            var storageKey = 'novel-reader-scroll:' + key;
            try {
                var stored = localStorage.getItem(storageKey);
                if (!stored) {
                    return null;
                }
                var value = JSON.parse(stored);
                if (typeof value === 'number') {
                    return { position: value, updatedUtc: new Date(0).toISOString() };
                }
                if (value && Number.isFinite(value.position) && typeof value.updatedUtc === 'string') {
                    return value;
                }
            } catch (error) {
                console.warn('Reading position could not be restored.', error);
            }
            return null;
        },
        bindScrollProgress: function (key, fallbackPosition) {
            var id = this._nextScrollBinding++;
            var storageKey = 'novel-reader-scroll:' + key;
            var saved = this.getSavedScrollPosition(key);
            var initialPosition = saved ? saved.position : fallbackPosition;
            if (Number.isFinite(initialPosition) && initialPosition > 0) {
                window.scrollTo(0, initialPosition);
            }
            var lastWrite = 0;
            var handler = function () {
                var now = Date.now();
                var maximum = Math.max(1, document.documentElement.scrollHeight - window.innerHeight);
                document.documentElement.style.setProperty('--reading-progress', (window.scrollY / maximum * 100) + '%');
                if (now - lastWrite < 500) {
                    return;
                }
                lastWrite = now;
                try {
                    localStorage.setItem(storageKey, JSON.stringify({
                        position: Math.round(window.scrollY),
                        updatedUtc: new Date().toISOString()
                    }));
                } catch (error) {
                    console.warn('Reading position could not be saved.', error);
                }
            };
            window.addEventListener('scroll', handler, { passive: true });
            handler();
            this._scrollBindings.set(id, handler);
            return id;
        },
        unbindScrollProgress: function (id) {
            var handler = this._scrollBindings.get(id);
            if (handler) {
                window.removeEventListener('scroll', handler);
                this._scrollBindings.delete(id);
            }
        }
    }
};

if ('serviceWorker' in navigator) {
    window.addEventListener('load', function () {
        navigator.serviceWorker.register('/service-worker.js')
            .then(function (registration) {
                var sendResources = function (entries) {
                    var urls = entries.map(function (entry) { return entry.name; })
                        .filter(function (name) {
                            try {
                                return new URL(name, window.location.origin).origin === window.location.origin;
                            } catch {
                                return false;
                            }
                        });
                    if (urls.length) {
                        navigator.serviceWorker.ready.then(function () {
                            (registration.active || navigator.serviceWorker.controller)?.postMessage({
                                type: 'CACHE_RESOURCES',
                                urls: urls
                            });
                        });
                    }
                };
                sendResources(performance.getEntriesByType('resource'));
                if ('PerformanceObserver' in window) {
                    var observer = new PerformanceObserver(function (list) {
                        sendResources(list.getEntries());
                    });
                    try {
                        observer.observe({ type: 'resource', buffered: true });
                    } catch {
                        observer.observe({ entryTypes: ['resource'] });
                    }
                }
            })
            .catch(function (error) {
                console.warn('Offline support could not be initialized.', error);
            });
    });
}
