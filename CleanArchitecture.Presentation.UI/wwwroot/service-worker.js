// Nur Push: kein Zwischenspeicher, keine Anmeldedaten, keine Messwerte.
self.addEventListener('push', (event) => {
    let message = {};
    try { message = event.data.json(); } catch (e) { /* Ohne lesbaren Inhalt trotzdem benachrichtigen */ }
    event.waitUntil(self.registration.showNotification(message.title || 'Blood Pressure', {
        body: message.body !== message.title ? message.body : undefined,
        icon: 'icon-192.png',
        tag: 'bp-notice'
    }));
});

self.addEventListener('notificationclick', (event) => {
    event.notification.close();
    const target = new URL('notifications', self.registration.scope).href;
    event.waitUntil((async () => {
        const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
        const open = windows.find((w) => w.url.startsWith(self.registration.scope));
        if (open) {
            try {
                await open.focus();
                await open.navigate(target);
                return;
            } catch (e) { /* Fenster wird nicht von diesem Worker gesteuert: neues öffnen */ }
        }
        await self.clients.openWindow(target);
    })());
});
