// The web side of DataDir.Flush (21 Nov): copies the files in memory into the browser's database (IndexedDB) now, so a save
// written just before the tab closes is still there next time. Unity's autoSyncPersistentDataPath alone kept nothing (measured
// with game/tools/web_save_check.py).
mergeInto(LibraryManager.library, {
  HollowtideDataFlush: function () {
    try {
      FS.syncfs(false, function (err) { if (err) console.warn("data: not kept in the browser: " + err); });
    } catch (e) { console.warn("data: not kept in the browser: " + e); }
  }
});
