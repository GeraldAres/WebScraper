import assert from 'node:assert/strict';
import test from 'node:test';
import 'fake-indexeddb/auto';
import { getAllNovels, init, putNovel } from './offline-db.js';

test('offline libraries are isolated by signed-in user and retained when switching accounts', async () => {
    const userA = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';
    const userB = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';

    await init(userA);
    await putNovel({ id: 'gutenberg:84', title: 'User A book' });

    await init(userB);
    assert.deepEqual(await getAllNovels(), []);
    await putNovel({ id: 'gutenberg:84', title: 'User B book' });

    await init(userA);
    assert.deepEqual((await getAllNovels()).map(novel => novel.title), ['User A book']);
});
