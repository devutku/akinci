// Çalıştırma: node --test tests/extension/background.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";

const source = readFileSync(new URL("../../src/Akinci.NativeHost/extension/background.js", import.meta.url), "utf8");

// nativeResponse: köprünün yanıtı, köprü kurulu değilse null. httpOk: 127.0.0.1 yedeğinin sonucu.
// settings: açılır penceredeki anahtarlar.
async function intercept({ nativeResponse, httpOk = false, filename = "arsiv.zip", settings = {} }) {
  const events = [];
  let onDetermining;
  const ignore = { addListener() {} };
  const chrome = {
    i18n: { getMessage: (key) => key },
    runtime: {
      lastError: null, onInstalled: ignore, onMessage: ignore,
      sendNativeMessage(host, payload, callback) {
        chrome.runtime.lastError = nativeResponse ? null : { message: "host not found" };
        callback(nativeResponse ?? undefined);
        chrome.runtime.lastError = null;
      }
    },
    storage: { local: { get: (keys, callback) => callback(settings) }, onChanged: ignore },
    contextMenus: { create() {}, onClicked: ignore },
    cookies: { getAll: async () => [] },
    downloads: {
      onDeterminingFilename: { addListener: (listener) => { onDetermining = listener; } },
      cancel: (id, callback) => { events.push("cancel"); callback(); },
      erase: () => events.push("erase")
    }
  };
  const fetch = async () => {
    events.push("http");
    if (!httpOk) throw new Error("ECONNREFUSED");
    return { ok: true };
  };
  vm.runInNewContext(source, { chrome, fetch, navigator: {}, console: { log() {}, warn() {}, error() {} } });

  onDetermining({ id: 1, url: `https://example.com/${filename}`, filename }, () => events.push("browser"));
  await new Promise((resolve) => setTimeout(resolve, 20));
  return events;
}

test("Akıncı kabul edince tarayıcının indirmesi iptal edilir", async () => {
  assert.deepEqual(await intercept({ nativeResponse: { status: "success" } }), ["cancel", "erase"]);
});

test("Akıncı kapalıyken indirmeyi tarayıcı sürdürür", async () => {
  assert.deepEqual(await intercept({ nativeResponse: { status: "error" } }), ["http", "browser"]);
});

test("Akıncı bağlantıyı reddederse ikinci kez gönderilmez, tarayıcı sürdürür", async () => {
  assert.deepEqual(await intercept({ nativeResponse: { status: "rejected" } }), ["browser"]);
});

test("köprü kurulu değilse yerel bağlantı kullanılır", async () => {
  assert.deepEqual(await intercept({ nativeResponse: null, httpOk: true }), ["http", "cancel", "erase"]);
});

test("yakalama kapatıldıysa indirmeyi tarayıcı yapar", async () => {
  const settings = { interceptDownloads: false };
  assert.deepEqual(await intercept({ nativeResponse: { status: "success" }, settings }), ["browser"]);
});

test("desteklenmeyen türlere dokunulmaz", async () => {
  assert.deepEqual(await intercept({ nativeResponse: { status: "success" }, filename: "sayfa.html" }), ["browser"]);
});
