// The web side of SaveSlot.cs: one saved game in the browser's local storage.
mergeInto(LibraryManager.library, {
  HollowtideSaveWrite: function (text) {
    try { localStorage.setItem("hollowtide-save-2", UTF8ToString(text)); } catch (e) { console.warn("save: not written: " + e); }
  },
  HollowtideSaveRead: function () {
    var text = null;
    try {
      localStorage.removeItem("hollowtide-save");   // the old name: those saves name the wrong map
      text = localStorage.getItem("hollowtide-save-2");
    } catch (e) { console.warn("save: not read: " + e); }
    if (text === null) return 0;
    var size = lengthBytesUTF8(text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },
  HollowtideSaveClear: function () {
    try { localStorage.removeItem("hollowtide-save-2"); } catch (e) { console.warn("save: not cleared: " + e); }
  }
});
