const HOST = "com.ocularorifice.host";

function isYouTube(url) {
  return /^https:\/\/(?:www\.|m\.)?youtube\.com\//i.test(url || "") ||
         /^https:\/\/youtu\.be\//i.test(url || "");
}

function badge(tabId, text) {
  chrome.action.setBadgeText({tabId, text});
  if (text) {
    setTimeout(() => chrome.action.setBadgeText({tabId, text: ""}), 1800);
  }
}

chrome.action.onClicked.addListener((tab) => {
  if (!tab || !tab.id || !isYouTube(tab.url)) {
    if (tab && tab.id) badge(tab.id, "!");
    return;
  }

  chrome.runtime.sendNativeMessage(HOST, { url: tab.url }, (response) => {
    if (chrome.runtime.lastError || !response || !response.ok) {
      badge(tab.id, "!");
      return;
    }
    badge(tab.id, "OK");
  });
});
