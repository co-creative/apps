// Makes an app work without a network. Every app publishes a copy (Directory.Build.targets). Apps share one origin, and so
// one cache storage: the names contain the app's own address.
self.importScripts("./service-worker-assets.js");

const scope = self.registration.scope;
const appCache = `app ${scope} ${self.assetsManifest.version}`;
const largeCache = `large ${scope}`;
const isLarge = url => url.includes("/CoCreative.Apps.Documents/lib/");
const isIgnored = url => /^service-worker/.test(url);

// The large files (OCR) are only kept once they were used. Their key has their hash, so a new version replaces them.
const largeFiles = new Map(self.assetsManifest.assets.filter(a => isLarge(a.url))
  .map(a => [new URL(a.url, scope).href, new URL(a.url + "?hash=" + encodeURIComponent(a.hash), scope).href]));

self.addEventListener("install", event => event.waitUntil((async () => {
  const requests = self.assetsManifest.assets.filter(a => !isLarge(a.url) && !isIgnored(a.url))
    .map(a => new Request(a.url, { integrity: a.hash, cache: "no-cache" }));
  await (await caches.open(appCache)).addAll(requests);
})()));

self.addEventListener("activate", event => event.waitUntil((async () => {
  for (const name of await caches.keys()) {
    if (name.startsWith(`app ${scope} `) && name !== appCache) await caches.delete(name);
  }
  const large = await caches.open(largeCache);
  const current = new Set(largeFiles.values());
  for (const request of await large.keys()) {
    if (!current.has(request.url)) await large.delete(request);
  }
})()));

self.addEventListener("fetch", event => {
  if (event.request.method === "GET" && event.request.url.startsWith(scope)) event.respondWith(answer(event.request));
});

async function answer(request) {
  const largeKey = largeFiles.get(request.url);
  if (largeKey) {
    const cache = await caches.open(largeCache);
    const cached = await cache.match(largeKey);
    if (cached) return cached;
    const response = await fetch(request);
    if (response.ok) await cache.put(largeKey, response.clone());
    return response;
  }
  const cache = await caches.open(appCache);
  return await cache.match(request.mode === "navigate" ? "index.html" : request) ?? await fetch(request);
}
