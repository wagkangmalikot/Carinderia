// Share the game link from the browser: the phone's share sheet (Messenger, Facebook, Viber...) when there is one,
// otherwise copy the link. Called from GameManager.Share.cs.
mergeInto(LibraryManager.library, {
  KainNaShare: function (urlPtr, textPtr) {
    var url = UTF8ToString(urlPtr), text = UTF8ToString(textPtr);
    try {
      if (navigator.share) { navigator.share({ title: "Kain Na!", text: text, url: url }).catch(function () {}); return 1; }
      if (navigator.clipboard) { navigator.clipboard.writeText(url); return 2; }
    } catch (e) {}
    return 0;
  },
  KainNaCopy: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    try { if (navigator.clipboard) { navigator.clipboard.writeText(url); return 1; } } catch (e) {}
    return 0;
  }
});
