import { randomBytes, randomUUID } from 'node:crypto';

if (process.env.RUN_LIVE_TESTS !== '1') {
    console.log('Skipped live Supabase RLS check. Set RUN_LIVE_TESTS=1 to opt in.');
} else {
    const supabaseUrl = process.env.Supabase__Url;
    const anonKey = process.env.Supabase__AnonKey;

    if (!supabaseUrl || !anonKey) {
        throw new Error('Set Supabase__Url and Supabase__AnonKey in the environment before opting in.');
    }

    const parsedUrl = new URL(supabaseUrl);
    if (parsedUrl.protocol !== 'https:') {
        throw new Error('Supabase__Url must use HTTPS.');
    }

    const apiBase = parsedUrl.href.replace(/\/+$/, '');
    const runId = randomUUID().replaceAll('-', '');
    const testEmailA = `rls-live-${runId}-a@example.com`;
    const testEmailB = `rls-live-${runId}-b@example.com`;
    const passwordA = randomBytes(24).toString('base64url') + 'A1!';
    const passwordB = randomBytes(24).toString('base64url') + 'B2!';

    function url(path) {
        return `${apiBase}/${path}`;
    }

    async function request(path, { method = 'GET', token, body, prefer } = {}) {
        const headers = {
            apikey: anonKey,
            Authorization: `Bearer ${token ?? anonKey}`
        };
        if (body !== undefined) {
            headers['Content-Type'] = 'application/json';
        }
        if (prefer) {
            headers.Prefer = prefer;
        }

        const response = await fetch(url(path), {
            method,
            headers,
            body: body === undefined ? undefined : JSON.stringify(body),
            redirect: 'error'
        });
        const text = await response.text();
        let data = null;
        if (text) {
            try {
                data = JSON.parse(text);
            } catch {
                data = text;
            }
        }
        return { response, data };
    }

    function requireSuccess(result, action) {
        if (!result.response.ok) {
            throw new Error(`${action} returned HTTP ${result.response.status}.`);
        }
        return result.data;
    }

    async function signUp(email, password, label) {
        const result = await request('auth/v1/signup', {
            method: 'POST',
            body: { email, password, data: { display_name: label } }
        });
        const data = requireSuccess(result, `${label} signup`);
        if (data?.access_token && data?.user?.id) {
            return data;
        }

        return null;
    }

    async function signIn(email, password, label) {
        const result = await request('auth/v1/token?grant_type=password', {
            method: 'POST',
            body: { email, password }
        });
        const data = requireSuccess(result, `${label} sign-in`);
        if (!data?.access_token || !data?.user?.id) {
            throw new Error(`${label} sign-in returned no authenticated session.`);
        }
        return data;
    }

    async function expectNoRowsOrDenied(path, token, label, method = 'GET', body) {
        const result = await request(path, {
            method,
            token,
            body,
            prefer: method === 'GET' ? undefined : 'return=representation'
        });
        if (result.response.status === 401 || result.response.status === 403) {
            return;
        }
        const data = requireSuccess(result, label);
        if (!Array.isArray(data) || data.length !== 0) {
            throw new Error(`${label} returned or changed a row owned by another user.`);
        }
    }

    async function getRows(table, filter, token) {
        const result = await request(`rest/v1/${table}?select=*&${filter}`, { token });
        const data = requireSuccess(result, `Read ${table}`);
        if (!Array.isArray(data)) {
            throw new Error(`Read ${table} returned an unexpected response.`);
        }
        return data;
    }

    async function insertOne(table, row, token, select) {
        const result = await request(`rest/v1/${table}?select=${select}`, {
            method: 'POST',
            token,
            body: row,
            prefer: 'return=representation'
        });
        const data = requireSuccess(result, `Insert ${table}`);
        if (!Array.isArray(data) || data.length !== 1) {
            throw new Error(`Insert ${table} did not return exactly one row.`);
        }
        return data[0];
    }

    async function deleteTestNovel(novelId, token) {
        if (!novelId || !token) {
            return;
        }

        const filter = `id=eq.${encodeURIComponent(novelId)}`;
        const deletion = await request(`rest/v1/novels?${filter}`, {
            method: 'DELETE',
            token,
            prefer: 'return=representation'
        });
        requireSuccess(deletion, 'Cleanup novel');

        for (const table of ['novels', 'chapters', 'reading_progress']) {
            const filterColumn = table === 'novels' ? 'id' : 'novel_id';
            const remaining = await getRows(
                table,
                `${filterColumn}=eq.${encodeURIComponent(novelId)}`,
                token
            );
            if (remaining.length !== 0) {
                throw new Error(`Cleanup left rows in ${table}.`);
            }
        }
    }

    async function runLiveCheck() {
        const anonymous = await request('rest/v1/novels?select=id');
        if (anonymous.response.status === 401 || anonymous.response.status === 403) {
            console.log('Anonymous novels request was denied.');
        } else {
            const rows = requireSuccess(anonymous, 'Anonymous novels request');
            if (!Array.isArray(rows) || rows.length !== 0) {
                throw new Error('Anonymous novels request returned rows.');
            }
            console.log('Anonymous novels request returned no rows.');
        }

        const userAResult = await signUp(testEmailA, passwordA, 'User A');
        if (!userAResult) {
            console.log('RLS checks requiring login were skipped: signup returned no session, usually because email confirmation is enabled. Temporarily disable Email Confirm in a disposable test project, then rerun.');
            return;
        }

        const userBResult = await signUp(testEmailB, passwordB, 'User B');
        if (!userBResult) {
            console.log('RLS checks requiring two users were skipped: User B signup returned no session, usually because email confirmation is enabled. Temporarily disable Email Confirm in a disposable test project, then rerun.');
            return;
        }

        const userA = await signIn(testEmailA, passwordA, 'User A');
        const userB = await signIn(testEmailB, passwordB, 'User B');
        const tokenA = userA.access_token;
        const tokenB = userB.access_token;
        const ownerA = userA.user.id;
        const profileA = await getRows('profiles', `id=eq.${encodeURIComponent(ownerA)}`, tokenA);
        if (profileA.length !== 1
            || profileA[0].display_name !== 'User A'
            || profileA[0].email !== testEmailA
            || !profileA[0].created_at
            || !profileA[0].last_sign_in_at) {
            throw new Error('User A profile is missing expected signup or sign-in fields.');
        }
        await expectNoRowsOrDenied(
            `rest/v1/profiles?select=id&id=eq.${encodeURIComponent(ownerA)}`,
            tokenB,
            'User B profile read'
        );
        const title = `RLS live test ${runId}`;
        const sourceId = `rls-${runId}`;
        let novelId;
        let cleanupError;

        try {
            const novel = await insertOne('novels', {
                user_id: ownerA,
                title,
                author: 'Disposable RLS check',
                source_name: 'rls-live-test',
                source_id: sourceId,
                source_url: 'https://example.invalid/rls-live-test',
                is_local_import: false
            }, tokenA, 'id,user_id,title');
            novelId = novel.id;

            const chapters = Array.from({ length: 30 }, (_, chapterIndex) => ({
                novel_id: novelId,
                user_id: ownerA,
                chapter_index: chapterIndex,
                source_name: 'rls-live-test',
                source_novel_id: sourceId,
                source_chapter_id: String(chapterIndex),
                title: `RLS test chapter ${chapterIndex + 1}`,
                content: `<p>Disposable RLS test content ${chapterIndex + 1}.</p>`
            }));
            const chapterResult = requireSuccess(await request(
                'rest/v1/chapters?on_conflict=novel_id,chapter_index&select=novel_id,user_id,chapter_index,title',
                {
                    method: 'POST',
                    token: tokenA,
                    body: chapters,
                    prefer: 'resolution=merge-duplicates,return=representation'
                }
            ), 'Insert chapters');
            if (!Array.isArray(chapterResult) || chapterResult.length !== 30) {
                throw new Error('Novel save did not create all 30 chapter rows.');
            }

            const progress = await insertOne('reading_progress', {
                user_id: ownerA,
                novel_id: novelId,
                chapter_index: 0,
                scroll_position: 3.25
            }, tokenA, 'user_id,novel_id,chapter_index,scroll_position');

            const ownNovel = await getRows('novels', `id=eq.${encodeURIComponent(novelId)}`, tokenA);
            const ownChapter = await getRows('chapters', `novel_id=eq.${encodeURIComponent(novelId)}`, tokenA);
            const ownProgress = await getRows('reading_progress', `novel_id=eq.${encodeURIComponent(novelId)}`, tokenA);
            if (ownNovel.length !== 1 || ownNovel[0].user_id !== ownerA
                || ownChapter.length !== 30 || ownChapter.some(row => row.user_id !== ownerA)
                || ownProgress.length !== 1 || ownProgress[0].user_id !== ownerA) {
                throw new Error('User A could not read all of their inserted rows.');
            }

            const violations = [];
            const check = async (label, action) => {
                try {
                    await action();
                } catch (error) {
                    violations.push(`${label}: ${error.message}`);
                }
            };

            const novelFilter = `id=eq.${encodeURIComponent(novelId)}`;
            const chapterFilter = `novel_id=eq.${encodeURIComponent(novelId)}`;
            const progressFilter = `novel_id=eq.${encodeURIComponent(novelId)}`;
            await check('User B novel read', () => expectNoRowsOrDenied(`rest/v1/novels?${novelFilter}`, tokenB, 'User B novel read'));
            await check('User B chapter read', () => expectNoRowsOrDenied(`rest/v1/chapters?${chapterFilter}`, tokenB, 'User B chapter read'));
            await check('User B progress read', () => expectNoRowsOrDenied(`rest/v1/reading_progress?${progressFilter}`, tokenB, 'User B progress read'));

            for (const [table, filter] of [
                ['novels', novelFilter],
                ['chapters', chapterFilter],
                ['reading_progress', progressFilter]
            ]) {
                await check(`User B ${table} update`, () => expectNoRowsOrDenied(
                    `rest/v1/${table}?${filter}`,
                    tokenB,
                    `User B ${table} update`,
                    'PATCH',
                    table === 'novels' ? { title: `forbidden ${runId}` }
                        : table === 'chapters' ? { title: `forbidden ${runId}` }
                            : { scroll_position: 99 }
                ));
            }

            for (const [table, filter] of [
                ['novels', novelFilter],
                ['chapters', chapterFilter],
                ['reading_progress', progressFilter]
            ]) {
                await check(`User B ${table} delete`, () => expectNoRowsOrDenied(
                    `rest/v1/${table}?${filter}`,
                    tokenB,
                    `User B ${table} delete`,
                    'DELETE'
                ));
            }

            const finalNovel = await getRows('novels', novelFilter, tokenA);
            const finalChapter = await getRows('chapters', chapterFilter, tokenA);
            const finalProgress = await getRows('reading_progress', progressFilter, tokenA);
            if (finalNovel.length !== 1 || finalNovel[0].title !== title
                || finalChapter.length !== 30 || finalChapter[0].title !== 'RLS test chapter 1'
                || finalProgress.length !== 1 || finalProgress[0].scroll_position !== progress.scroll_position) {
                violations.push('User B changed or removed User A data.');
            }

            if (violations.length > 0) {
                throw new Error(violations.join(' '));
            }
        } finally {
            try {
                await deleteTestNovel(novelId, tokenA);
            } catch (error) {
                cleanupError = error;
            }
            if (cleanupError) {
                throw new Error(`Cleanup failed: ${cleanupError.message}`);
            }
        }

        console.log('Profile fields, 30-chapter novel save, two-user ownership/isolation, update/delete denial, and row cleanup checks passed.');
        console.log('Disposable auth users remain in Supabase Auth; remove them from the dashboard if desired.');
    }

    runLiveCheck().catch(error => {
        console.error(`Live Supabase RLS check failed: ${error.message}`);
        process.exitCode = 1;
    });
}
