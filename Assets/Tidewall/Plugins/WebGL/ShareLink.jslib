mergeInto(LibraryManager.library, {
  // 0 = waiting, 1 = copied, 2 = failed
  ShareLinkCopyState: function () {
    return window.tidewallCopyState === undefined ? 0 : window.tidewallCopyState;
  },

  ShareLinkAddress: function () {
    var address = window.location.href;
    var size = lengthBytesUTF8(address) + 1;
    var buffer = _malloc(size);
    stringToUTF8(address, buffer, size);
    return buffer;
  },

  ShareLinkCopy: function (textPtr) {
    var text = UTF8ToString(textPtr);
    window.tidewallCopyState = 0;
    if (!navigator.clipboard || !navigator.clipboard.writeText) {
      window.tidewallCopyState = 2;
      return;
    }
    navigator.clipboard.writeText(text).then(function () {
      window.tidewallCopyState = 1;
    }).catch(function () {
      window.tidewallCopyState = 2;
    });
  },
});
