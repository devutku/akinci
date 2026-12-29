// Akıncı Downloader Browser Integration Service Worker (Silent Interceptor)

const HOST_NAME = "com.akinci.downloader";
const IPC_ENDPOINT = "http://127.0.0.1:49500/add-download/";

// IDM-benzeri otomatik yakalanacak dosya uzantıları
const TARGET_EXTENSIONS = [
  // Arşivler & Disk Kalıpları
  ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso", ".img", ".vmdk",
  // Yürütülebilir / Kurulum Paketleri
  ".exe", ".msi", ".bat", ".cmd", ".apk", ".dmg", ".pkg", ".deb", ".rpm",
  // Medya & Video / Ses
  ".mp4", ".mkv", ".avi", ".mov", ".flv", ".webm", ".mp3", ".wav", ".flac", ".aac",
  // Büyük Belgeler & İkili Dosyalar
  ".pdf", ".bin", ".rom"
];

let interceptDownloadsEnabled = true;
chrome.storage.local.get(["interceptDownloads"], (data) => {
  if (data && data.interceptDownloads !== undefined) {
    interceptDownloadsEnabled = data.interceptDownloads;
  }
});
chrome.storage.onChanged.addListener((changes) => {
  if (changes.interceptDownloads) {
    interceptDownloadsEnabled = changes.interceptDownloads.newValue;
  }
});

// Dosya adı veya URL eşleşiyor mu kontrolü
function shouldIntercept(filename, url) {
  if (!interceptDownloadsEnabled) return false;
  const target = (filename || url || "").toLowerCase().split("?")[0].split("#")[0];
  return TARGET_EXTENSIONS.some(ext => target.endsWith(ext));
}

// Belirtilen URL ve Referrer için tarayıcıdaki tüm çerezleri (Cloudflare cf_clearance dahil) topla
async function getCookiesForUrl(targetUrl, referrerUrl) {
  try {
    let cookies = [];
    if (targetUrl) {
      cookies = await chrome.cookies.getAll({ url: targetUrl });
    }
    if ((!cookies || cookies.length === 0) && referrerUrl) {
      cookies = await chrome.cookies.getAll({ url: referrerUrl });
    }
    if (cookies && cookies.length > 0) {
      return cookies.map(c => `${c.name}=${c.value}`).join("; ");
    }
  } catch (err) {
    console.warn("[Akıncı] Çerezler alınamadı:", err);
  }
  return "";
}

// 1. Sağ tık menüsü
chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.create({
    id: "akinci-download-link",
    title: "Akıncı ile İndir",
    contexts: ["link", "image", "video", "audio"]
  });
});

chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  if (info.menuItemId === "akinci-download-link") {
    const targetUrl = info.linkUrl || info.srcUrl;
    if (targetUrl) {
      const cookies = await getCookiesForUrl(targetUrl, tab?.url);
      await sendOrDownloadInBrowser(targetUrl, tab?.url, null, cookies);
    }
  }
});

// Yakalanan indirmeyi Akıncı'ya aktarır. Tarayıcının indirmesi ancak Akıncı kabul ettikten sonra iptal edilir;
// Akıncı kapalıysa veya bağlantıyı indiremiyorsa dosyayı tarayıcı indirmeye devam eder.
async function handOverDownload(downloadItem) {
  const cookies = await getCookiesForUrl(downloadItem.url, downloadItem.referrer);
  const accepted = await sendToAkinci(downloadItem.url, downloadItem.referrer, downloadItem.filename, cookies);
  if (accepted) {
    chrome.downloads.cancel(downloadItem.id, () => {
      // İndirme çubuğundaki kalıntıyı temizle
      chrome.downloads.erase({ id: downloadItem.id });
    });
  }
  return accepted;
}

// Kullanıcının "Akıncı ile indir" dediği bağlantı: Akıncı kapalıysa veya bağlantıyı almazsa dosyayı tarayıcı indirir.
// "success": Akıncı aldı, "browser": tarayıcı indiriyor, "failed": ikisi de olmadı.
async function sendOrDownloadInBrowser(url, referrer, customFileName, cookies) {
  if (await sendToAkinci(url, referrer, customFileName, cookies)) return "success";
  try {
    await chrome.downloads.download({ url });
    return "browser";
  } catch (err) {
    console.warn("[Akıncı] Tarayıcı da indiremedi:", err);
    return "failed";
  }
}

// 2. Sessiz Otomatik Yakalama (Determining Filename aşamasında yakalama)
// Tarayıcı dosya adını kesinleştirmek için yanıtımızı bekler; bu sırada indirmeyi Akıncı'ya aktarmayı deneriz
if (chrome.downloads && chrome.downloads.onDeterminingFilename) {
  chrome.downloads.onDeterminingFilename.addListener((downloadItem, suggest) => {
    // Eklentinin tarayıcıya bıraktığı indirme yeniden Akıncı'ya gönderilmez
    const startedHere = downloadItem.byExtensionId === chrome.runtime.id;
    if (startedHere || !shouldIntercept(downloadItem.filename, downloadItem.url)) {
      suggest();
      return;
    }
    handOverDownload(downloadItem).then(accepted => {
      if (!accepted) suggest();
    }, () => suggest());
    return true; // suggest() daha sonra çağrılacak
  });
} else if (chrome.downloads && chrome.downloads.onCreated) {
  // Eski API / Fallback desteği
  chrome.downloads.onCreated.addListener((downloadItem) => {
    if (shouldIntercept(downloadItem.filename, downloadItem.url)) {
      handOverDownload(downloadItem);
    }
  });
}

// 3. HLS (.m3u8), DASH (.mpd) ve Medya Akışlarını Koklama (IDM Tarzı Sniffer)
if (chrome.webRequest && chrome.webRequest.onHeadersReceived) {
  chrome.webRequest.onHeadersReceived.addListener(
    (details) => {
      if (!details.tabId || details.tabId < 0) return;

      const url = details.url.toLowerCase().split("?")[0];
      const isStreamUrl = url.endsWith(".m3u8") || url.endsWith(".mpd");

      let isStreamMime = false;
      if (details.responseHeaders) {
        const ctHeader = details.responseHeaders.find(
          (h) => h.name && h.name.toLowerCase() === "content-type"
        );
        const ct = (ctHeader?.value || "").toLowerCase();
        isStreamMime =
          ct.includes("application/vnd.apple.mpegurl") ||
          ct.includes("application/x-mpegurl") ||
          ct.includes("application/dash+xml") ||
          ct.includes("audio/x-mpegurl");
      }

      if (isStreamUrl || isStreamMime) {
        // Sekmedeki içerik scriptine medya bulundu bildirimi fırlat
        try {
          chrome.tabs.sendMessage(details.tabId, {
            type: "AKINCI_MEDIA_DETECTED",
            streamUrl: details.url,
            tabTitle: details.initiator || ""
          }, () => {
            if (chrome.runtime.lastError) {
              // Sekme henüz hazır değilse hata yoksayılır
            }
          });
        } catch { }
      }
    },
    { urls: ["<all_urls>"] },
    ["responseHeaders"]
  );
}

// 4. İçerik Scriptinden (Sayfadaki Butonlardan) Gelen İndirme İsteklerini Karşıla
chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (message && message.type === "AKINCI_DOWNLOAD_STREAM") {
    (async () => {
      const targetUrl = message.streamUrl;
      const tabUrl = sender?.tab ? sender.tab.url : "";
      const pageTitle = sender?.tab ? sender.tab.title : message.title;
      const cookies = await getCookiesForUrl(targetUrl, tabUrl);

      let customFileName = (pageTitle || "live_stream")
        .replace(/[\\/:*?"<>|]/g, "_")
        .trim();
      if (!customFileName.endsWith(".ts") && !customFileName.endsWith(".mp4")) {
        customFileName += ".ts";
      }

      const accepted = await sendToAkinci(targetUrl, tabUrl, customFileName, cookies);
      sendResponse({ status: accepted ? "success" : "failed" });
    })();
    return true; // Async yanıt için
  }

  if (message && message.type === "AKINCI_DOWNLOAD_URL") {
    (async () => {
      const targetUrl = message.url;
      const tabUrl = sender?.tab ? sender.tab.url : (message.referrer || "");
      const cookies = await getCookiesForUrl(targetUrl, tabUrl);
      const customFileName = message.customFileName || null;

      sendResponse({ status: await sendOrDownloadInBrowser(targetUrl, tabUrl, customFileName, cookies) });
    })();
    return true; // Async yanıt için
  }
});

// 5. Akıncı Motoruna İletme (Native Messaging Host veya HTTP IPC). Akıncı indirmeyi kabul ettiyse true döner.
async function sendToAkinci(url, referrer, customFileName, cookies) {
  const payload = {
    url: url,
    referrer: referrer || "",
    customFileName: customFileName || null,
    cookies: cookies || "",
    userAgent: navigator.userAgent || ""
  };

  // 1. Önce Native Messaging Host üzerinden dene
  const response = await sendViaNativeHost(payload);
  if (response?.status === "success") {
    console.log("[Akıncı] Başarıyla aktarıldı:", response);
    return true;
  }
  if (response?.status === "rejected") {
    console.warn("[Akıncı] Bağlantı kabul edilmedi:", response);
    return false;
  }

  // 2. Köprü kurulu değilse veya uygulamaya ulaşamadıysa doğrudan yerel bağlantıyı dene
  return fallbackHttpIpc(payload);
}

function sendViaNativeHost(payload) {
  return new Promise((resolve) => {
    try {
      chrome.runtime.sendNativeMessage(HOST_NAME, payload, (response) => {
        resolve(chrome.runtime.lastError ? null : response);
      });
    } catch {
      resolve(null);
    }
  });
}

async function fallbackHttpIpc(payload) {
  try {
    const res = await fetch(IPC_ENDPOINT, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    });
    if (res.ok) {
      console.log("[Akıncı] HTTP IPC ile başarıyla kuyruğa alındı.");
    } else {
      console.error("[Akıncı] HTTP IPC hatası:", res.statusText);
    }
    return res.ok;
  } catch (e) {
    console.error("[Akıncı] Akıncı masaüstü uygulaması çalışmıyor olabilir:", e);
    return false;
  }
}
