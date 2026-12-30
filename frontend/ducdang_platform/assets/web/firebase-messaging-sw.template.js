/* Parameterized Web Push Service Worker Template (`platform_notifications`).
 * @trace US-061-05 FR-061-15 | spec: specs/061-core-flutter-platform/spec.md
 */
importScripts('__FIREBASE_SDK_PATH__/firebase-app-compat.js');
importScripts('__FIREBASE_SDK_PATH__/firebase-messaging-compat.js');

const FIREBASE_CONFIG = __FIREBASE_CONFIG_JSON__;
const DEFAULT_TITLE = '__DEFAULT_TITLE__';
const DEFAULT_BODY = '__DEFAULT_BODY__';
const ICON_PATH = '__ICON_PATH__';
const ROUTE_MAP = __ROUTE_MAP_JSON__;

firebase.initializeApp(FIREBASE_CONFIG);
const messaging = firebase.messaging();

messaging.onBackgroundMessage((payload) => {
  const title = payload?.notification?.title || DEFAULT_TITLE;
  const body = payload?.notification?.body || DEFAULT_BODY;
  const routeKey = (payload?.data?.routeKey || '').toLowerCase();
  const targetUrl = ROUTE_MAP[routeKey] || '/';
  return self.registration.showNotification(title, {
    body,
    icon: ICON_PATH,
    data: { targetUrl },
  });
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const targetUrl = event.notification?.data?.targetUrl || '/';
  event.waitUntil(clients.openWindow(targetUrl));
});
