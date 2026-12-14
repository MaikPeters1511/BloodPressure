// Web-Push: Zugriff für PushInterop. Endpunkt und Schlüssel werden nicht gespeichert oder ausgegeben.
window.bpPush = (function () {
    const worker = 'service-worker.js';
    const supported = () => 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;

    const toBytes = (base64Url) => {
        const base64 = (base64Url + '='.repeat((4 - base64Url.length % 4) % 4)).replace(/-/g, '+').replace(/_/g, '/');
        return Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
    };

    const current = async () => {
        const registration = await navigator.serviceWorker.getRegistration();
        return registration ? registration.pushManager.getSubscription() : null;
    };

    return {
        state: () => ({ supported: supported(), permission: supported() ? Notification.permission : 'default' }),
        requestPermission: () => Notification.requestPermission(),
        subscribe: async (publicKey) => {
            await navigator.serviceWorker.register(worker);
            const registration = await navigator.serviceWorker.ready;
            const key = toBytes(publicKey);
            let subscription = await registration.pushManager.getSubscription();
            // Nach einem Schlüsselwechsel des Servers ist die alte Subscription wertlos.
            const used = subscription && subscription.options.applicationServerKey;
            if (used && new Uint8Array(used).join() !== key.join()) {
                await subscription.unsubscribe();
                subscription = null;
            }
            subscription = subscription || await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: key });
            const json = subscription.toJSON();
            return { endpoint: json.endpoint, keys: { p256dh: json.keys.p256dh, auth: json.keys.auth } };
        },
        unsubscribe: async () => {
            const subscription = supported() ? await current() : null;
            if (subscription) { await subscription.unsubscribe(); }
        },
        getItem: (key) => { try { return localStorage.getItem(key); } catch (e) { return null; } },
        setItem: (key, value) => {
            try {
                if (value === null) { localStorage.removeItem(key); } else { localStorage.setItem(key, value); }
            } catch (e) { /* Speicher blockiert: gilt bis zum Neuladen */ }
        }
    };
})();
