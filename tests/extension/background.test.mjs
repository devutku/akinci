// Çalıştırma: node --test tests/extension/background.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";

const source = readFileSync(new URL("../../src/Akinci.NativeHost/extension/background.js", import.meta.url), "utf8");

// nativeResponse: köprünün yanıtı, köprü kurulu değilse null. httpOk: 127.0.0.1 yedeğinin sonucu.
// settings: açılır penceredeki anahtarlar.
// ask: sayfadaki düğmeden gelen istek; verilirse yakalama yerine bunun yanıtı denenir.
async function intercept({ nativeResponse, httpOk = false, filename = "arsiv.zip", settings = {}, startedBy, ask }) {
  const events = [];
  let onDetermining, onMessage;
  const ignore = { addListener() {} };
  const chrome = {
    i18n: { getMessage: (key) => key },
    runtime: {
      id: "akinci", lastError: null, onInstalled: ignore,
      onMessage: { addListener: (listener) => { onMessage = listener; } },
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
      erase: () => events.push("erase"),
      download: async () => { events.push("browser"); return 2; }
    }
  };
  const fetch = async () => {
    events.push("http");
    if (!httpOk) throw new Error("ECONNREFUSED");
    return { ok: true };
  };
  vm.runInNewContext(source, { chrome, fetch, navigator: {}, console: { log() {}, warn() {}, error() {} } });

  if (ask) onMessage({ type: ask, url: "https://example.com/a.zip", streamUrl: "https://example.com/a.m3u8" }, {}, (reply) => events.push(reply.status));
  else onDetermining({ id: 1, url: `https://example.com/${filename}`, filename, byExtensionId: startedBy }, () => events.push("browser"));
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

test("eklentinin tarayıcıya bıraktığı indirme yeniden Akıncı'ya gönderilmez", async () => {
  assert.deepEqual(await intercept({ nativeResponse: { status: "success" }, startedBy: "akinci" }), ["browser"]);
});

test("düğmeyle istenen dosyayı Akıncı alırsa tarayıcı indirmez", async () => {
  assert.deepEqual(await intercept({ nativeResponse: { status: "success" }, ask: "AKINCI_DOWNLOAD_URL" }), ["success"]);
});

test("Akıncı kapalıyken düğmeyle istenen dosyayı tarayıcı indirir", async () => {
  assert.deepEqual(await intercept({ nativeResponse: null, ask: "AKINCI_DOWNLOAD_URL" }), ["http", "browser", "browser"]);
});

test("Akıncı kapalıyken yayın için başarı söylenmez", async () => {
  assert.deepEqual(await intercept({ nativeResponse: null, ask: "AKINCI_DOWNLOAD_STREAM" }), ["http", "failed"]);
});
