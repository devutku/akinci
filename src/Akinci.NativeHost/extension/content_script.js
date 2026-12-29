// Akıncı Downloader - Media & Link Copy Overlay Content Script

(function () {
    const CLOSE_ICON = '<svg viewBox="0 0 16 16" width="16" height="16" fill="none" stroke="currentColor" stroke-width="1.2"><path d="M3.5 3.5l9 9M12.5 3.5l-9 9"/></svg>';

    let overlayRoot = null;
    let currentMediaBadge = null;
    let currentCopyBadge = null;
    let detectedStreams = new Map();

    let copyPromptEnabled = true;
    if (chrome.storage && chrome.storage.local) {
        chrome.storage.local.get(["copyPromptEnabled"], (data) => {
            if (data && data.copyPromptEnabled !== undefined) {
                copyPromptEnabled = data.copyPromptEnabled;
            }
        });
        chrome.storage.onChanged.addListener((changes) => {
            if (changes.copyPromptEnabled) {
                copyPromptEnabled = changes.copyPromptEnabled.newValue;
            }
        });
    }

    let lastPromptedUrl = null;
    let lastPromptedTime = 0;

    // Ortak Overlay Kök Kapsayıcısını Hazırla (Sağ Üst)
    function ensureOverlayRoot() {
        if (!overlayRoot || !document.body.contains(overlayRoot)) {
            overlayRoot = document.getElementById("akinci-overlay-root");
            if (!overlayRoot) {
                overlayRoot = document.createElement("div");
                overlayRoot.id = "akinci-overlay-root";
                document.body.appendChild(overlayRoot);
            }
        }
        return overlayRoot;
    }

    // 1. Akış / Medya Dinleyicisi
    chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
        if (message.type === "AKINCI_MEDIA_DETECTED") {
            handleMediaDetected(message.streamUrl, document.title || message.tabTitle);
            sendResponse({ received: true });
        }
    });

    function handleMediaDetected(streamUrl, title) {
        if (!streamUrl || detectedStreams.has(streamUrl)) {
            return;
        }

        detectedStreams.set(streamUrl, {
            url: streamUrl,
            title: title || document.title || "Canlı Akış",
            detectedAt: Date.now()
        });

        renderMediaBadge(streamUrl, title);
    }

    function renderMediaBadge(streamUrl, title) {
        if (currentMediaBadge && document.body.contains(currentMediaBadge)) {
            return;
        }

        const root = ensureOverlayRoot();
        const container = document.createElement("div");
        container.className = "akinci-media-badge-container";
        container.id = "akinci-stream-overlay";

        const isLive = !streamUrl.includes(".mp4") && (streamUrl.includes(".m3u8") || streamUrl.includes(".mpd"));
        const displayTitle = (title || document.title || "Canlı Yayın").trim();

        container.innerHTML = `
            <div class="akinci-media-badge">
                <span class="akinci-media-title" title="${escapeHtml(displayTitle)}">${escapeHtml(displayTitle)}</span>
                <button class="akinci-media-btn" id="akinci-trigger-download">${isLive ? "Yayını indir" : "Videoyu indir"}</button>
                <button class="akinci-close-btn" id="akinci-dismiss-btn" title="Kapat" aria-label="Kapat">${CLOSE_ICON}</button>
            </div>
        `;

        root.appendChild(container);
        currentMediaBadge = container;

        const downloadBtn = container.querySelector("#akinci-trigger-download");
        const dismissBtn = container.querySelector("#akinci-dismiss-btn");

        downloadBtn.addEventListener("click", () => {
            sendAndShowResult(downloadBtn, {
                type: "AKINCI_DOWNLOAD_STREAM",
                streamUrl: streamUrl,
                title: displayTitle
            }, () => dismissElement(container, () => {
                currentMediaBadge = null;
            }));
        });

        dismissBtn.addEventListener("click", () => {
            dismissElement(container, () => {
                currentMediaBadge = null;
            });
        });
    }

    // 2. Kopyalanan Bağlantı (Clipboard Copy) Algılayıcı ve Sağ Üst Pop-up
    function isValidDownloadUrl(text) {
        if (!text || typeof text !== "string") return false;
        text = text.trim();
        if (text.length < 8 || text.length > 2048 || /\s/.test(text)) return false;

        try {
            const u = new URL(text);
            if (u.protocol !== "http:" && u.protocol !== "https:" && u.protocol !== "ftp:") {
                return false;
            }
            if (u.hostname === "localhost" || u.hostname === "127.0.0.1" || u.hostname === "::1") {
                return false;
            }
            return true;
        } catch {
            return false;
        }
    }

    function extractFileNameFromUrl(url) {
        try {
            const u = new URL(url);
            const pathname = u.pathname;
            let filename = pathname.substring(pathname.lastIndexOf("/") + 1);
            if (filename) {
                filename = decodeURIComponent(filename);
                if (filename.length > 0) return filename;
            }
            return u.hostname + (u.pathname.length > 1 ? u.pathname : "");
        } catch {
            return url.length > 35 ? url.substring(0, 32) + "..." : url;
        }
    }

    function handleDetectedCopiedUrl(url) {
        if (!copyPromptEnabled || !isValidDownloadUrl(url)) return;

        url = url.trim();

        // Son 5 saniye içinde aynı link için zaten bildirim gösterildiyse tekrarlama
        const now = Date.now();
        if (url === lastPromptedUrl && (now - lastPromptedTime) < 5000) {
            return;
        }

        lastPromptedUrl = url;
        lastPromptedTime = now;

        renderCopyBadge(url);
    }

    function renderCopyBadge(url) {
        const root = ensureOverlayRoot();

        // Önceki kopyalama rozeti varsa temizle
        if (currentCopyBadge && document.body.contains(currentCopyBadge)) {
            dismissElement(currentCopyBadge, () => {
                showNewCopyBadge(root, url);
            });
        } else {
            showNewCopyBadge(root, url);
        }
    }

    function showNewCopyBadge(root, url) {
        const container = document.createElement("div");
        container.className = "akinci-media-badge-container";
        container.id = "akinci-copy-overlay";

        const displayFileName = extractFileNameFromUrl(url);

        container.innerHTML = `
            <div class="akinci-copy-badge">
                <span class="akinci-media-title" title="${escapeHtml(url)}">${escapeHtml(displayFileName)}</span>
                <button class="akinci-media-btn" id="akinci-trigger-copy-download">Akıncı ile indir</button>
                <button class="akinci-close-btn" id="akinci-dismiss-copy-btn" title="Kapat" aria-label="Kapat">${CLOSE_ICON}</button>
                <div class="akinci-progress-track">
                    <div class="akinci-progress-bar"></div>
                </div>
            </div>
        `;

        root.appendChild(container);
        currentCopyBadge = container;

        const downloadBtn = container.querySelector("#akinci-trigger-copy-download");
        const dismissBtn = container.querySelector("#akinci-dismiss-copy-btn");
        const badgeElem = container.querySelector(".akinci-copy-badge");

        let dismissTimeout = null;
        let isHovered = false;
        let sent = false;

        function startDismissTimer(durationMs) {
            clearTimeout(dismissTimeout);
            dismissTimeout = setTimeout(() => {
                if (!isHovered) {
                    dismissElement(container, () => {
                        if (currentCopyBadge === container) {
                            currentCopyBadge = null;
                        }
                    });
                }
            }, durationMs);
        }

        // 6 saniyelik otomatik kapanma süresi
        startDismissTimer(6000);

        badgeElem.addEventListener("mouseenter", () => {
            isHovered = true;
            clearTimeout(dismissTimeout);
        });

        badgeElem.addEventListener("mouseleave", () => {
            isHovered = false;
            if (sent) return; // Sonuç gösterildikten sonra kendi kapanır
            startDismissTimer(3000); // Fare çekildiğinde 3 saniye sonra kapat
        });

        downloadBtn.addEventListener("click", () => {
            clearTimeout(dismissTimeout);
            sent = true;
            container.querySelector(".akinci-progress-track").remove();
            sendAndShowResult(downloadBtn, {
                type: "AKINCI_DOWNLOAD_URL",
                url: url,
                title: displayFileName,
                referrer: window.location.href
            }, () => dismissElement(container, () => {
                if (currentCopyBadge === container) {
                    currentCopyBadge = null;
                }
            }));
        });

        dismissBtn.addEventListener("click", () => {
            clearTimeout(dismissTimeout);
            dismissElement(container, () => {
                if (currentCopyBadge === container) {
                    currentCopyBadge = null;
                }
            });
        });
    }

    // Bağlantıyı gönderir ve düğmede gerçekten ne olduğunu yazar
    async function sendAndShowResult(button, message, close) {
        button.disabled = true;
        button.textContent = "Gönderiliyor…";
        const reply = await chrome.runtime.sendMessage(message).catch(() => null);
        const texts = { success: "Akıncı'ya eklendi", browser: "Tarayıcı indiriyor" };
        const text = texts[reply?.status];
        button.textContent = text || "Akıncı açık değil";
        button.classList.add(text ? "akinci-success" : "akinci-failed");
        setTimeout(close, text ? 2000 : 4000);
    }

    function dismissElement(elem, callback) {
        if (elem && elem.parentNode) {
            elem.style.transition = "opacity 0.25s ease, transform 0.25s ease";
            elem.style.opacity = "0";
            elem.style.transform = "translateY(-12px) scale(0.95)";
            setTimeout(() => {
                if (elem && elem.parentNode) {
                    elem.parentNode.removeChild(elem);
                }
                if (callback) callback();
            }, 250);
        } else {
            if (callback) callback();
        }
    }

    function escapeHtml(str) {
        return (str || "")
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#039;");
    }

    // 3. Kullanıcının seçip kopyaladığı indirme bağlantısını yakala (Ctrl+C / Menüden Kopyala).
    // Panonun içeriği okunmaz; yalnızca kullanıcının sayfada seçtiği metne bakılır.
    // Sağ tıkla bağlantı indirme, eklentinin "Akıncı ile İndir" bağlam menüsüyle yapılır.
    document.addEventListener("copy", () => {
        const selectedText = window.getSelection()?.toString()?.trim();
        if (isValidDownloadUrl(selectedText)) {
            handleDetectedCopiedUrl(selectedText);
        }
    }, true);
})();
