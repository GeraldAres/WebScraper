import { openDB } from 'idb';

const DB_PREFIX = 'novel-reader-';
const VERSION = 3;
const DB_OPEN_TIMEOUT_MS = 10000;

let dbPromise;
let dbName;

function db() {
    if (!dbName) {
        throw new Error('Sign in before opening offline library storage.');
    }
    dbPromise ??= openDB(dbName, VERSION, {
        upgrade(database) {
            if (!database.objectStoreNames.contains('novels')) {
                database.createObjectStore('novels', { keyPath: 'id' });
            }
            if (!database.objectStoreNames.contains('chapters')) {
                database.createObjectStore('chapters', { keyPath: ['novelId', 'chapterId'] });
            }
            if (!database.objectStoreNames.contains('jobs')) {
                database.createObjectStore('jobs', { keyPath: 'id' });
            }
            if (!database.objectStoreNames.contains('imagePages')) {
                database.createObjectStore('imagePages', { keyPath: ['novelId', 'chapterId', 'pageIndex'] });
            }
            if (!database.objectStoreNames.contains('syncQueue')) {
                database.createObjectStore('syncQueue', { keyPath: 'id' });
            }
        },
        blocked() {
            console.warn('IndexedDB upgrade is blocked by another open app tab.');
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
                    reject(new Error('IndexedDB upgrade is blocked by another open app tab. Close or refresh older tabs, then try again.'));
                }, DB_OPEN_TIMEOUT_MS);
            })
        ]);
    } finally {
        clearTimeout(timeoutId);
    }
}

export async function init(userId) {
    if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(userId ?? '')) {
        throw new Error('A valid signed-in user is required for offline library storage.');
    }
    const nextDbName = `${DB_PREFIX}${userId.toLowerCase()}`;
    if (dbName !== nextDbName) {
        if (dbPromise) {
            (await dbPromise).close();
        }
        dbPromise = undefined;
        dbName = nextDbName;
    }
    await waitForDb();
    await markRunningJobsInterrupted();
    if (navigator.storage && navigator.storage.persist) {
        try {
            return await navigator.storage.persist();
        } catch (error) {
            console.warn('Persistent browser storage request failed.', error);
        }
    }
    return false;
}

async function markRunningJobsInterrupted() {
    const database = await db();
    const jobs = await database.getAll('jobs');
    for (const job of jobs) {
        if (job.status === 'running') {
            job.status = 'interrupted';
            job.finishedUtc = new Date().toISOString();
            await database.put('jobs', job);
        }
    }
}

export async function putNovel(novel) {
    await (await db()).put('novels', novel);
}

export async function putImportedNovel(novel, chapters, imagePages = []) {
    const database = await db();
    const stores = imagePages.length ? ['novels', 'chapters', 'imagePages'] : ['novels', 'chapters'];
    const transaction = database.transaction(stores, 'readwrite');
    await transaction.objectStore('novels').put(novel);
    for (const chapter of chapters) {
        await transaction.objectStore('chapters').put(chapter);
    }
    for (const page of imagePages) {
        await transaction.objectStore('imagePages').put(page);
    }
    await transaction.done;
}

export async function getNovel(id) {
    return (await db()).get('novels', id);
}

export async function getAllNovels() {
    return (await db()).getAll('novels');
}

export async function enqueueSyncAction(action) {
    await (await db()).put('syncQueue', action);
}

export async function getPendingSyncActions() {
    return (await db()).getAll('syncQueue');
}

export async function deletePendingSyncAction(id) {
    await (await db()).delete('syncQueue', id);
}

export async function putChapter(chapter) {
    await (await db()).put('chapters', chapter);
}

export async function getChapter(novelId, chapterId) {
    return (await db()).get('chapters', [novelId, chapterId]);
}

export async function getChaptersForNovel(novelId) {
    const all = await (await db()).getAll('chapters');
    return all.filter((chapter) => chapter.novelId === novelId)
        .sort((a, b) => a.index - b.index);
}

export async function getImagePagesForChapter(novelId, chapterId) {
    const pages = await (await db()).getAll('imagePages');
    return pages.filter(page => page.novelId === novelId && page.chapterId === chapterId)
        .sort((a, b) => a.pageIndex - b.pageIndex);
}

export async function getImagePageUrls(novelId, chapterId) {
    const pages = await getImagePagesForChapter(novelId, chapterId);
    return pages.map(page => URL.createObjectURL(page.blob));
}

export function revokeImagePageUrls(urls) {
    for (const url of urls) {
        URL.revokeObjectURL(url);
    }
}

export async function putJob(job) {
    await (await db()).put('jobs', job);
}

export async function getJob(id) {
    return (await db()).get('jobs', id);
}

export async function getJobsForNovel(novelId) {
    const all = await (await db()).getAll('jobs');
    return all.filter((job) => job.novelId === novelId);
}

export async function getAllJobs() {
    return (await db()).getAll('jobs');
}

export async function deleteNovel(id) {
    const database = await db();
    const transaction = database.transaction(['novels', 'chapters', 'jobs', 'imagePages'], 'readwrite');
    const chapters = await transaction.objectStore('chapters').getAll();
    for (const chapter of chapters) {
        if (chapter.novelId === id) {
            await transaction.objectStore('chapters').delete([chapter.novelId, chapter.chapterId]);
        }
    }
    const jobs = await transaction.objectStore('jobs').getAll();
    for (const job of jobs) {
        if (job.novelId === id) {
            await transaction.objectStore('jobs').delete(job.id);
        }
    }
    const pages = await transaction.objectStore('imagePages').getAll();
    for (const page of pages) {
        if (page.novelId === id) {
            await transaction.objectStore('imagePages').delete([page.novelId, page.chapterId, page.pageIndex]);
        }
    }
    await transaction.objectStore('novels').delete(id);
    await transaction.done;
}

export async function getStorageInfo() {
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
