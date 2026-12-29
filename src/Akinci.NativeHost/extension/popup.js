// Akıncı eklentisinin araç çubuğundan açılan penceresi

const IPC_ENDPOINT = "http://127.0.0.1:49500/add-download/";
const MAX_STRIP_PARTS = 24;

const TARGET_EXTENSIONS = [
  ".zip", ".rar", ".7z", ".tar", ".gz", ".iso", ".img",
  ".exe", ".msi", ".apk", ".deb", ".rpm",
  ".mp4", ".mkv", ".avi", ".webm", ".mp3", ".wav", ".flac",
  ".pdf", ".bin"
];

let grabbedUrls = [];
const $ = (id) => document.getElementById(id);

document.addEventListener("DOMContentLoaded", () => {
  $("versionText").textContent = `Eklenti sürümü ${chrome.runtime.getManifest().version}`;

  // 1. Tercihler (varsayılan: ikisi de açık)
  chrome.storage.local.get(["interceptDownloads", "copyPromptEnabled"], (data) => {
    $("toggleIntercept").checked = data.interceptDownloads !== false;
    $("toggleCopyPrompt").checked = data.copyPromptEnabled !== false;
  });
  $("toggleIntercept").addEventListener("change", (e) => chrome.storage.local.set({ interceptDownloads: e.target.checked }));
  $("toggleCopyPrompt").addEventListener("change", (e) => chrome.storage.local.set({ copyPromptEnabled: e.target.checked }));

  // 2. Akıncı açık mı
  checkDesktopConnection();

  // 3. Açık sayfadaki dosyalar
  $("btnGrabLinks").addEventListener("click", findFiles);
  $("btnSendAllGrabbed").addEventListener("click", sendFiles);
});

function showResult(text, failed = false) {
  $("grabCountText").textContent = text;
  $("grabCountText").classList.toggle("failed", failed);
  $("grabResults").hidden = false;
}

async function findFiles() {
  $("grabList").replaceChildren();
  $("sendStrip").hidden = true;
  $("btnSendAllGrabbed").hidden = true;
  grabbedUrls = [];

  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  try {
    const results = await chrome.scripting.executeScript({
      target: { tabId: tab.id },
      func: extractDownloadLinksOnPage,
      args: [TARGET_EXTENSIONS]
    });
    grabbedUrls = results[0]?.result || [];
  } catch (err) {
    // Tarayıcının kendi sayfaları ve mağaza sayfaları eklentilere kapalıdır
    console.warn("[Akıncı] Sayfa taranamadı:", err);
    showResult("Tarayıcı bu sayfanın taranmasına izin vermiyor.", true);
    return;
  }

  if (grabbedUrls.length === 0) {
    showResult("Bu sayfada indirilecek dosya yok.");
    return;
  }

  showResult(`${grabbedUrls.length} dosya bulundu`);
  $("grabList").append(...grabbedUrls.map((item) => {
    const row = document.createElement("li");
    const type = document.createElement("i");
    const name = document.createElement("span");
    row.title = item.url;
    type.textContent = item.filename.split(".").pop().toLowerCase();
    name.textContent = item.filename;
    row.append(type, name);
    return row;
  }));
  $("btnGrabLinks").textContent = "Yeniden bul";
  $("btnSendAllGrabbed").textContent = grabbedUrls.length === 1 ? "Dosyayı indir" : `${grabbedUrls.length} dosyayı indir`;
  $("btnSendAllGrabbed").disabled = false;
  $("btnSendAllGrabbed").hidden = false;
}

// Dosyaları Akıncı'ya gönderir. Akıncı'nın almadıklarını tarayıcı indirir; sonuç ikisini ayrı söyler.
async function sendFiles() {
  const button = $("btnSendAllGrabbed");
  const files = grabbedUrls;
  button.disabled = true;
  button.textContent = "Gönderiliyor…";
  $("btnGrabLinks").disabled = true;

  const parts = Array.from({ length: Math.min(files.length, MAX_STRIP_PARTS) }, () => document.createElement("i"));
  $("sendStrip").replaceChildren(...parts);
  $("sendStrip").hidden = false;

  const counts = { success: 0, browser: 0, failed: 0 };
  let sent = 0;
  await Promise.all(files.map(async (item, index) => {
    await new Promise((resolve) => setTimeout(resolve, index * 100));
    const reply = await chrome.runtime.sendMessage({
      type: "AKINCI_DOWNLOAD_URL",
      url: item.url,
      customFileName: item.filename || null
    }).catch(() => null);
    const status = reply?.status in counts ? reply.status : "failed";
    counts[status]++;
    if (status === "failed") return;
    sent++;
    parts.slice(0, Math.floor(sent / files.length * parts.length)).forEach((p) => p.classList.add("done"));
  }));

  $("btnGrabLinks").disabled = false;
  const results = [];
  if (counts.success) results.push(`${counts.success} dosya Akıncı'ya eklendi`);
  if (counts.browser) results.push(`${counts.browser} dosyayı tarayıcı indiriyor`);
  if (counts.failed) results.push(`${counts.failed} dosya indirilemedi`);
  showResult(results.join(", "), counts.failed > 0);
  button.hidden = true;
  if (counts.success < files.length) checkDesktopConnection();
}

async function checkDesktopConnection() {
  let connected = false;
  try {
    const res = await fetch(IPC_ENDPOINT, { method: "OPTIONS", signal: AbortSignal.timeout(1200) });
    connected = res.ok;
  } catch { }

  $("statusLabel").className = `status ${connected ? "connected" : "disconnected"}`;
  $("statusLabel").textContent = connected ? "Akıncı açık" : "Akıncı kapalı";
  $("disconnectedBanner").hidden = connected;
}

// Sayfa içinde çalıştırılacak fonksiyon
function extractDownloadLinksOnPage(extensions) {
  const anchors = Array.from(document.querySelectorAll("a[href]"));
  const seen = new Set();
  const list = [];

  anchors.forEach(a => {
    const href = a.href;
    if (!href || seen.has(href)) return;

    try {
      const u = new URL(href);
      if (u.protocol !== "http:" && u.protocol !== "https:" && u.protocol !== "ftp:") return;

      const path = u.pathname;
      const hasMatchingExt = extensions.some(ext => path.toLowerCase().endsWith(ext));

      if (hasMatchingExt) {
        seen.add(href);
        const filename = path.substring(path.lastIndexOf("/") + 1);
        list.push({
          url: href,
          filename: decodeURIComponent(filename)
        });
      }
    } catch { }
  });

  return list;
}
