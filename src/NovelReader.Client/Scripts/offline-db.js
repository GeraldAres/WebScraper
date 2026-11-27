import { openDB } from 'idb';

const DB_NAME = 'novel-reader';
const VERSION = 1;

let dbPromise;

function db() {
    dbPromise ??= openDB(DB_NAME, VERSION, {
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
        }
    });
    return dbPromise;
}

export async function init() {
    await db();
    await markRunningJobsInterrupted();
    if (navigator.storage && navigator.storage.persist) {
        try {
            await navigator.storage.persist();
        } catch {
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
    }
}

export async function putNovel(novel) {
    await (await db()).put('novels', novel);
}

export async function getNovel(id) {
    return (await db()).get('novels', id);
}

export async function getAllNovels() {
    return (await db()).getAll('novels');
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
