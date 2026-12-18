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
  // Photo mode: share the picture (phones) or download it. Returns 1 shared, 2 downloaded, 0 failed.
  KainNaPhoto: function (b64Ptr, namePtr) {
    var b64 = UTF8ToString(b64Ptr), name = UTF8ToString(namePtr);
    try {
      var bin = atob(b64), bytes = new Uint8Array(bin.length);
      for (var i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
      var blob = new Blob([bytes], { type: "image/png" });
      if (typeof File !== "undefined" && navigator.canShare) {
        var file = new File([blob], name, { type: "image/png" });
        if (navigator.canShare({ files: [file] })) {
          navigator.share({ files: [file], title: "Kain Na!" }).catch(function () {});
          return 1;
        }
      }
      var a = document.createElement("a");
      a.href = URL.createObjectURL(blob);
      a.download = name;
      document.body.appendChild(a);
      a.click();
      setTimeout(function () { URL.revokeObjectURL(a.href); a.remove(); }, 2000);
      return 2;
    } catch (e) {}
    return 0;
  },
  KainNaCopy: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    try { if (navigator.clipboard) { navigator.clipboard.writeText(url); return 1; } } catch (e) {}
    return 0;
  }
});
