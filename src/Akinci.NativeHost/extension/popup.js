// Akıncı Downloader Extension Popup Controller

const IPC_ENDPOINT = "http://127.0.0.1:49500/add-download/";

const TARGET_EXTENSIONS = [
  ".zip", ".rar", ".7z", ".tar", ".gz", ".iso", ".img",
  ".exe", ".msi", ".apk", ".deb", ".rpm",
  ".mp4", ".mkv", ".avi", ".webm", ".mp3", ".wav", ".flac",
  ".pdf", ".bin"
];

let grabbedUrls = [];

document.addEventListener("DOMContentLoaded", async () => {
  const statusDot = document.getElementById("statusDot");
  const statusLabel = document.getElementById("statusLabel");
  const disconnectedBanner = document.getElementById("disconnectedBanner");

  const toggleIntercept = document.getElementById("toggleIntercept");
  const toggleCopyPrompt = document.getElementById("toggleCopyPrompt");

  const btnGrabLinks = document.getElementById("btnGrabLinks");
  const grabResults = document.getElementById("grabResults");
  const grabCountText = document.getElementById("grabCountText");
  const grabList = document.getElementById("grabList");
  const btnSendAllGrabbed = document.getElementById("btnSendAllGrabbed");

  // 1. Ayarları Yükle
  chrome.storage.local.get(["interceptDownloads", "copyPromptEnabled"], (data) => {
    toggleIntercept.checked = data.interceptDownloads !== false; // Varsayılan true
    toggleCopyPrompt.checked = data.copyPromptEnabled !== false; // Varsayılan true
  });

  toggleIntercept.addEventListener("change", () => {
    chrome.storage.local.set({ interceptDownloads: toggleIntercept.checked });
  });

  toggleCopyPrompt.addEventListener("change", () => {
    chrome.storage.local.set({ copyPromptEnabled: toggleCopyPrompt.checked });
  });

  // 2. Akıncı Masaüstü Bağlantısını Kontrol Et
  checkDesktopConnection(statusDot, statusLabel, disconnectedBanner);

  // 3. Aktif Sayfadaki İndirilebilir Linkleri Tara (Link Grabber)
  btnGrabLinks.addEventListener("click", async () => {
    const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    if (!tab || !tab.id) return;

    try {
      const results = await chrome.scripting.executeScript({
        target: { tabId: tab.id },
        func: extractDownloadLinksOnPage,
        args: [TARGET_EXTENSIONS]
      });

      const links = results[0]?.result || [];
      grabbedUrls = links;

      grabList.innerHTML = "";
      if (links.length === 0) {
        grabCountText.textContent = "İndirilebilir bağlantı bulunamadı";
        btnSendAllGrabbed.style.display = "none";
      } else {
        grabCountText.textContent = `${links.length} adet dosya bağlantısı bulundu`;
        btnSendAllGrabbed.style.display = "block";

        links.forEach(item => {
          const li = document.createElement("li");
          li.className = "grab-item";
          li.title = item.url;
          li.textContent = item.text || item.filename || item.url;
          grabList.appendChild(li);
        });
      }

      grabResults.style.display = "block";
    } catch (err) {
      console.warn("Link tarama hatası:", err);
      grabCountText.textContent = "Bu sayfada tarama yapılamıyor";
      grabResults.style.display = "block";
      btnSendAllGrabbed.style.display = "none";
    }
  });

  // 4. Tüm Taranan Linkleri Akıncı'ya Aktar
  btnSendAllGrabbed.addEventListener("click", () => {
    if (grabbedUrls.length === 0) return;

    btnSendAllGrabbed.textContent = "Aktarılıyor...";
    btnSendAllGrabbed.disabled = true;

    grabbedUrls.forEach((item, index) => {
      setTimeout(() => {
        chrome.runtime.sendMessage({
          type: "AKINCI_DOWNLOAD_URL",
          url: item.url,
          customFileName: item.filename || null
        });
      }, index * 100);
    });

    setTimeout(() => {
      btnSendAllGrabbed.textContent = "Akıncı'ya Aktarıldı ✓";
    }, grabbedUrls.length * 100 + 400);
  });
});

async function checkDesktopConnection(statusDot, statusLabel, disconnectedBanner) {
  try {
    const controller = new AbortController();
    const timeoutId = setTimeout(() => controller.abort(), 1200);

    const res = await fetch(IPC_ENDPOINT, {
      method: "OPTIONS",
      signal: controller.signal
    });
    clearTimeout(timeoutId);

    if (res.status === 204 || res.ok) {
      statusDot.className = "status-dot connected";
      statusLabel.textContent = "Akıncı Bağlı";
      disconnectedBanner.style.display = "none";
      return;
    }
  } catch { }

  statusDot.className = "status-dot disconnected";
  statusLabel.textContent = "Bağlantı Yok";
  disconnectedBanner.style.display = "block";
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

      const path = u.pathname.toLowerCase();
      const hasMatchingExt = extensions.some(ext => path.endsWith(ext));

      if (hasMatchingExt) {
        seen.add(href);
        const filename = path.substring(path.lastIndexOf("/") + 1);
        list.push({
          url: href,
          filename: decodeURIComponent(filename),
          text: (a.textContent || "").trim() || filename
        });
      }
    } catch { }
  });

  return list;
}
