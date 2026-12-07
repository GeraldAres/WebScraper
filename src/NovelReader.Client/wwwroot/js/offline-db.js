// node_modules/idb/build/index.js
var instanceOfAny = (object, constructors) => constructors.some((c) => object instanceof c);
var idbProxyableTypes;
var cursorAdvanceMethods;
function getIdbProxyableTypes() {
  return idbProxyableTypes || (idbProxyableTypes = [
    IDBIndex,
    IDBObjectStore,
    IDBCursor,
    IDBDatabase,
    IDBTransaction
  ]);
}
function getCursorAdvanceMethods() {
  return cursorAdvanceMethods || (cursorAdvanceMethods = ["advance", "continue", "continuePrimaryKey"].map((method) => IDBCursor.prototype[method]));
}
var transactionDoneMap = /* @__PURE__ */ new WeakMap();
var transformCache = /* @__PURE__ */ new WeakMap();
var reverseTransformCache = /* @__PURE__ */ new WeakMap();
function promisifyRequest(request) {
  const promise = new Promise((resolve, reject) => {
    const unlisten = () => {
      request.removeEventListener("success", success);
      request.removeEventListener("error", error);
    };
    const success = () => {
      resolve(wrap(request.result));
      unlisten();
    };
    const error = () => {
      reject(request.error);
      unlisten();
    };
    request.addEventListener("success", success);
    request.addEventListener("error", error);
  });
  reverseTransformCache.set(promise, request);
  return promise;
}
function cacheDonePromiseForTransaction(tx) {
  if (transactionDoneMap.has(tx))
    return;
  const done = new Promise((resolve, reject) => {
    const unlisten = () => {
      tx.removeEventListener("complete", complete);
      tx.removeEventListener("error", error);
      tx.removeEventListener("abort", error);
    };
    const complete = () => {
      resolve();
      unlisten();
    };
    const error = () => {
      reject(tx.error || new DOMException("AbortError", "AbortError"));
      unlisten();
    };
    tx.addEventListener("complete", complete);
    tx.addEventListener("error", error);
    tx.addEventListener("abort", error);
  });
  transactionDoneMap.set(tx, done);
}
var idbProxyTraps = {
  get(target, prop, receiver) {
    if (target instanceof IDBTransaction) {
      if (prop === "done")
        return transactionDoneMap.get(target);
      if (prop === "store") {
        return receiver.objectStoreNames[1] ? void 0 : receiver.objectStore(receiver.objectStoreNames[0]);
      }
    }
    return wrap(target[prop]);
  },
  set(target, prop, value) {
    target[prop] = value;
    return true;
  },
  has(target, prop) {
    if (target instanceof IDBTransaction && (prop === "done" || prop === "store")) {
      return true;
    }
    return prop in target;
  }
};
function replaceTraps(callback) {
  idbProxyTraps = callback(idbProxyTraps);
}
function wrapFunction(func) {
  if (getCursorAdvanceMethods().includes(func)) {
    return function(...args) {
      func.apply(unwrap(this), args);
      return wrap(this.request);
    };
  }
  return function(...args) {
    return wrap(func.apply(unwrap(this), args));
  };
}
function transformCachableValue(value) {
  if (typeof value === "function")
    return wrapFunction(value);
  if (value instanceof IDBTransaction)
    cacheDonePromiseForTransaction(value);
  if (instanceOfAny(value, getIdbProxyableTypes()))
    return new Proxy(value, idbProxyTraps);
  return value;
}
function wrap(value) {
  if (value instanceof IDBRequest)
    return promisifyRequest(value);
  if (transformCache.has(value))
    return transformCache.get(value);
  const newValue = transformCachableValue(value);
  if (!Object.is(newValue, value)) {
    transformCache.set(value, newValue);
    reverseTransformCache.set(newValue, value);
  }
  return newValue;
}
var unwrap = (value) => reverseTransformCache.get(value);
function openDB(name, version, { blocked, upgrade, blocking, terminated } = {}) {
  const request = indexedDB.open(name, version);
  const openPromise = wrap(request);
  if (upgrade) {
    request.addEventListener("upgradeneeded", (event) => {
      upgrade(wrap(request.result), event.oldVersion, event.newVersion, wrap(request.transaction), event);
    });
  }
  if (blocked) {
    request.addEventListener("blocked", (event) => blocked(
      // Casting due to https://github.com/microsoft/TypeScript-DOM-lib-generator/pull/1405
      event.oldVersion,
      event.newVersion,
      event
    ));
  }
  openPromise.then((db2) => {
    if (terminated)
      db2.addEventListener("close", () => terminated());
    if (blocking) {
      db2.addEventListener("versionchange", (event) => blocking(event.oldVersion, event.newVersion, event));
    }
  }).catch(() => {
  });
  return openPromise;
}
var readMethods = ["get", "getKey", "getAll", "getAllKeys", "count"];
var writeMethods = ["put", "add", "delete", "clear"];
var cachedMethods = {};
function getMethod(target, prop) {
  if (!(target instanceof IDBDatabase && !(prop in target) && typeof prop === "string")) {
    return;
  }
  if (cachedMethods[prop])
    return cachedMethods[prop];
  const targetFuncName = prop.replace(/FromIndex$/, "");
  const useIndex = prop !== targetFuncName;
  const isWrite = writeMethods.includes(targetFuncName);
  if (
    // Bail if the target doesn't exist on the target. Eg, getAll isn't in Edge.
    !(targetFuncName in (useIndex ? IDBIndex : IDBObjectStore).prototype) || !(isWrite || readMethods.includes(targetFuncName))
  ) {
    return;
  }
  const method = async function(storeName, ...args) {
    const tx = this.transaction(storeName, isWrite ? "readwrite" : "readonly");
    let target2 = tx.store;
    if (useIndex)
      target2 = target2.index(args.shift());
    return (await Promise.all([
      target2[targetFuncName](...args),
      isWrite && tx.done
    ]))[0];
  };
  return cachedMethods[prop] = method;
}
replaceTraps((oldTraps) => ({
  ...oldTraps,
  get: (target, prop, receiver) => getMethod(target, prop) || oldTraps.get(target, prop, receiver),
  has: (target, prop) => !!getMethod(target, prop) || oldTraps.has(target, prop)
}));
var advanceMethodProps = ["advance", "continue", "continuePrimaryKey"];
var methodMap = {};
var advanceResults = /* @__PURE__ */ new WeakMap();
var ittrProxiedCursorToOriginalProxy = /* @__PURE__ */ new WeakMap();
var cursorIteratorTraps = {
  get(target, prop) {
    if (!advanceMethodProps.includes(prop))
      return target[prop];
    let cachedFunc = methodMap[prop];
    if (!cachedFunc) {
      cachedFunc = methodMap[prop] = function(...args) {
        advanceResults.set(this, ittrProxiedCursorToOriginalProxy.get(this)[prop](...args));
      };
    }
    return cachedFunc;
  }
};
async function* iterate(...args) {
  let cursor = this;
  if (!(cursor instanceof IDBCursor)) {
    cursor = await cursor.openCursor(...args);
  }
  if (!cursor)
    return;
  cursor = cursor;
  const proxiedCursor = new Proxy(cursor, cursorIteratorTraps);
  ittrProxiedCursorToOriginalProxy.set(proxiedCursor, cursor);
  reverseTransformCache.set(proxiedCursor, unwrap(cursor));
  while (cursor) {
    yield proxiedCursor;
    cursor = await (advanceResults.get(proxiedCursor) || cursor.continue());
    advanceResults.delete(proxiedCursor);
  }
}
function isIteratorProp(target, prop) {
  return prop === Symbol.asyncIterator && instanceOfAny(target, [IDBIndex, IDBObjectStore, IDBCursor]) || prop === "iterate" && instanceOfAny(target, [IDBIndex, IDBObjectStore]);
}
replaceTraps((oldTraps) => ({
  ...oldTraps,
  get(target, prop, receiver) {
    if (isIteratorProp(target, prop))
      return iterate;
    return oldTraps.get(target, prop, receiver);
  },
  has(target, prop) {
    return isIteratorProp(target, prop) || oldTraps.has(target, prop);
  }
}));

// Scripts/offline-db.js
var DB_PREFIX = "novel-reader-";
var VERSION = 3;
var DB_OPEN_TIMEOUT_MS = 1e4;
var dbPromise;
var dbName;
function db() {
  if (!dbName) {
    throw new Error("Sign in before opening offline library storage.");
  }
  dbPromise ??= openDB(dbName, VERSION, {
    upgrade(database) {
      if (!database.objectStoreNames.contains("novels")) {
        database.createObjectStore("novels", { keyPath: "id" });
      }
      if (!database.objectStoreNames.contains("chapters")) {
        database.createObjectStore("chapters", { keyPath: ["novelId", "chapterId"] });
      }
      if (!database.objectStoreNames.contains("jobs")) {
        database.createObjectStore("jobs", { keyPath: "id" });
      }
      if (!database.objectStoreNames.contains("imagePages")) {
        database.createObjectStore("imagePages", { keyPath: ["novelId", "chapterId", "pageIndex"] });
      }
      if (!database.objectStoreNames.contains("syncQueue")) {
        database.createObjectStore("syncQueue", { keyPath: "id" });
      }
    },
    blocked() {
      console.warn("IndexedDB upgrade is blocked by another open app tab.");
    }
  });
  return dbPromise;
}
async function waitForDb() {
  let timeoutId;
  try {
    return await Promise.race([
      db(),
      new Promise((_, reject) => {
        timeoutId = setTimeout(() => {
          reject(new Error("IndexedDB upgrade is blocked by another open app tab. Close or refresh older tabs, then try again."));
        }, DB_OPEN_TIMEOUT_MS);
      })
    ]);
  } finally {
    clearTimeout(timeoutId);
  }
}
async function init(userId) {
  if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(userId ?? "")) {
    throw new Error("A valid signed-in user is required for offline library storage.");
  }
  const nextDbName = `${DB_PREFIX}${userId.toLowerCase()}`;
  if (dbName !== nextDbName) {
    if (dbPromise) {
      (await dbPromise).close();
    }
    dbPromise = void 0;
    dbName = nextDbName;
  }
  await waitForDb();
  await markRunningJobsInterrupted();
  if (navigator.storage && navigator.storage.persist) {
    try {
      return await navigator.storage.persist();
    } catch (error) {
      console.warn("Persistent browser storage request failed.", error);
    }
  }
  return false;
}
async function markRunningJobsInterrupted() {
  const database = await db();
  const jobs = await database.getAll("jobs");
  for (const job of jobs) {
    if (job.status === "running") {
      job.status = "interrupted";
      job.finishedUtc = (/* @__PURE__ */ new Date()).toISOString();
      await database.put("jobs", job);
    }
  }
}
async function putNovel(novel) {
  await (await db()).put("novels", novel);
}
async function putImportedNovel(novel, chapters, imagePages = []) {
  const database = await db();
  const stores = imagePages.length ? ["novels", "chapters", "imagePages"] : ["novels", "chapters"];
  const transaction = database.transaction(stores, "readwrite");
  await transaction.objectStore("novels").put(novel);
  for (const chapter of chapters) {
    await transaction.objectStore("chapters").put(chapter);
  }
  for (const page of imagePages) {
    await transaction.objectStore("imagePages").put(page);
  }
  await transaction.done;
}
async function getNovel(id) {
  return (await db()).get("novels", id);
}
async function getAllNovels() {
  return (await db()).getAll("novels");
}
async function enqueueSyncAction(action) {
  await (await db()).put("syncQueue", action);
}
async function getPendingSyncActions() {
  return (await db()).getAll("syncQueue");
}
async function deletePendingSyncAction(id) {
  await (await db()).delete("syncQueue", id);
}
async function putChapter(chapter) {
  await (await db()).put("chapters", chapter);
}
async function getChapter(novelId, chapterId) {
  return (await db()).get("chapters", [novelId, chapterId]);
}
async function getChaptersForNovel(novelId) {
  const all = await (await db()).getAll("chapters");
  return all.filter((chapter) => chapter.novelId === novelId).sort((a, b) => a.index - b.index);
}
async function getImagePagesForChapter(novelId, chapterId) {
  const pages = await (await db()).getAll("imagePages");
  return pages.filter((page) => page.novelId === novelId && page.chapterId === chapterId).sort((a, b) => a.pageIndex - b.pageIndex);
}
async function getImagePageUrls(novelId, chapterId) {
  const pages = await getImagePagesForChapter(novelId, chapterId);
  return pages.map((page) => URL.createObjectURL(page.blob));
}
function revokeImagePageUrls(urls) {
  for (const url of urls) {
    URL.revokeObjectURL(url);
  }
}
async function putJob(job) {
  await (await db()).put("jobs", job);
}
async function getJob(id) {
  return (await db()).get("jobs", id);
}
async function getJobsForNovel(novelId) {
  const all = await (await db()).getAll("jobs");
  return all.filter((job) => job.novelId === novelId);
}
async function getAllJobs() {
  return (await db()).getAll("jobs");
}
async function deleteNovel(id) {
  const database = await db();
  const transaction = database.transaction(["novels", "chapters", "jobs", "imagePages"], "readwrite");
  const chapters = await transaction.objectStore("chapters").getAll();
  for (const chapter of chapters) {
    if (chapter.novelId === id) {
      await transaction.objectStore("chapters").delete([chapter.novelId, chapter.chapterId]);
    }
  }
  const jobs = await transaction.objectStore("jobs").getAll();
  for (const job of jobs) {
    if (job.novelId === id) {
      await transaction.objectStore("jobs").delete(job.id);
    }
  }
  const pages = await transaction.objectStore("imagePages").getAll();
  for (const page of pages) {
    if (page.novelId === id) {
      await transaction.objectStore("imagePages").delete([page.novelId, page.chapterId, page.pageIndex]);
    }
  }
  await transaction.objectStore("novels").delete(id);
  await transaction.done;
}
async function getStorageInfo() {
  const storage = navigator.storage;
  if (!storage || !storage.estimate) {
    return { usage: null, quota: null, persistent: false };
  }
  const estimate = await storage.estimate();
  const persistent = storage.persisted ? await storage.persisted() : false;
  return {
    usage: estimate.usage ?? null,
    quota: estimate.quota ?? null,
    persistent
  };
}
export {
  deleteNovel,
  deletePendingSyncAction,
  enqueueSyncAction,
  getAllJobs,
  getAllNovels,
  getChapter,
  getChaptersForNovel,
  getImagePageUrls,
  getImagePagesForChapter,
  getJob,
  getJobsForNovel,
  getNovel,
  getPendingSyncActions,
  getStorageInfo,
  init,
  putChapter,
  putImportedNovel,
  putJob,
  putNovel,
  revokeImagePageUrls
};
