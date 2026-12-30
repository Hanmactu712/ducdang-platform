/* Sample Web Push Service Worker (sandbox stub; replace placeholders for live FCM mode). */
const DEFAULT_TITLE = 'Platform Sample';
const DEFAULT_BODY = 'You have a new notification.';
const ICON_PATH = '/icons/Icon-192.png';
const ROUTE_MAP = { home: '/', legal: '/legal' };

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const targetUrl = event.notification?.data?.targetUrl || '/';
  event.waitUntil(clients.openWindow(targetUrl));
});
