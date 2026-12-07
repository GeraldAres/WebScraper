import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import test from 'node:test';
import JSZip from 'jszip';
import 'fake-indexeddb/auto';
import { DOMParser } from 'linkedom';
import { parseEpubArchive, parseImageArchive, sanitizeChapterHtml, splitPlainText } from './local-import-core.js';
import { parseFile, prepareImageImportForInterop, saveImageImport } from './local-import.js';
import { deleteNovel, getAllJobs, getChaptersForNovel, getImagePagesForChapter, init, putChapter, putJob, putNovel } from './offline-db.js';

globalThis.DOMParser = DOMParser;
const testUserId = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';

test('splits BOM-prefixed UTF-8 novel text at chapter and Roman numeral headings', async () => {
    const text = await readFile(new URL('../../../tests/NovelReader.Tests/Fixtures/import-sample.txt', import.meta.url), 'utf8');
    const chapters = splitPlainText(text);

    assert.deepEqual(chapters.map(chapter => chapter.title), ['Introduction', 'Chapter 1: Beginning', 'II. Turning Point', 'CHAPTER 3']);
    assert.match(chapters[1].text, /First chapter content/);
});

test('falls back to fixed-size text sections when no headings are detected', () => {
    const chapters = splitPlainText('x'.repeat(25000));
    assert.deepEqual(chapters.map(chapter => chapter.title), ['Section 1', 'Section 2', 'Section 3']);
});

test('sanitizes imported HTML to the reader allowlist', () => {
    const sanitized = sanitizeChapterHtml('<p onclick="x()">Safe<script>bad()</script><img src=x><strong>text</strong></p>');
    assert.equal(sanitized, '<p>Safe<strong>text</strong></p>');
});

test('parses TXT files and gives clear errors for unsupported, corrupt and oversized files', async () => {
    const textBook = await parseFile(new File(['\uFEFFChapter 1\nHello.'], 'sample.txt'), 1024);
    assert.equal(textBook.chapters.length, 1);
    assert.match(textBook.chapters[0].html, /<p>Hello\.<\/p>/);

    await assert.rejects(
        parseFile(new File(['content'], 'sample.pdf'), 1024),
        /Unsupported file type/
    );
    await assert.rejects(
        parseFile(new File(['not a zip'], 'broken.epub'), 1024),
        /corrupt or is not a valid EPUB/
    );
    await assert.rejects(
        parseFile(new File(['too big'], 'large.txt'), 2),
        /larger than the 1 MB import limit/
    );
});

test('reads an EPUB title, author, cover and chapters in spine order', async () => {
    const fixture = async name => readFile(new URL(`../../../tests/NovelReader.Tests/Fixtures/epub/${name}`, import.meta.url), 'utf8');
    const zip = new JSZip();
    zip.file('META-INF/container.xml', await fixture('container.xml'));
    zip.file('OEBPS/book.opf', await fixture('book.opf'));
    zip.file('OEBPS/chapter2.xhtml', await fixture('chapter2.xhtml'));
    zip.file('OEBPS/chapter1.xhtml', await fixture('chapter1.xhtml'));
    zip.file('OEBPS/cover.svg', await fixture('cover.svg'));

    const book = await parseEpubArchive(zip);

    assert.equal(book.title, 'Sample EPUB');
    assert.equal(book.author, 'Example Writer');
    assert.equal(book.chapters[0].title, 'First');
    assert.equal(book.chapters[1].title, 'Second');
    assert.match(book.coverUrl, /^data:image\/svg\+xml;base64,/);
    assert.doesNotMatch(book.chapters[0].html, /onclick|script/i);
});

test('parses image archives into naturally sorted folder chapters and root-file chapters', async () => {
    const zip = new JSZip();
    zip.file('Chapter 10/page1.png', 'ten');
    zip.file('Chapter 2/page10.jpg', 'ten');
    zip.file('Chapter 2/page2.jpg', 'two');
    zip.file('single10.webp', 'ten');
    zip.file('single2.gif', 'two');
    zip.file('__MACOSX/._ignored.jpg', 'ignored');

    const parsed = await parseImageArchive(zip);

    assert.deepEqual(parsed.chapters.map(chapter => chapter.title), ['Chapter 2', 'Chapter 10', 'single2', 'single10']);
    assert.deepEqual(parsed.chapters[0].pages.map(page => page.name), ['page2.jpg', 'page10.jpg']);
    assert.equal(parsed.chapters[0].imagePageCount, 2);
    assert.equal(parsed.chapters[0].pages[0].mimeType, 'image/jpeg');
    await assert.rejects(parseImageArchive(zip, 4), /unpacked import limit/);

    const archive = await zip.generateAsync({ type: 'blob' });
    const loadedZip = await JSZip.loadAsync(archive);
    let decompressed = false;
    loadedZip.files['Chapter 2/page2.jpg'].async = async () => {
        decompressed = true;
        return new Blob(['page']);
    };
    await assert.rejects(parseImageArchive(loadedZip, 4), /unpacked import limit/);
    assert.equal(decompressed, false);

    const imported = await parseFile(new File([archive], 'pages.cbz'), 20 * 1024 * 1024, 50 * 1024 * 1024);
    assert.equal(imported.isImageImport, true);
    assert.equal(imported.chapters.length, 4);
    await assert.rejects(
        parseFile({ name: 'large.zip', size: 51 * 1024 * 1024 }, 20 * 1024 * 1024, 50 * 1024 * 1024),
        /larger than the 50 MB import limit/
    );
});

test('saves image blobs with imported metadata and removes them when the novel is deleted', async () => {
    await init(testUserId);
    const imported = prepareImageImportForInterop({
        isImageImport: true,
        title: 'Image book',
        chapters: [{
            title: 'Chapter 1',
            imagePageCount: 1,
            pages: [{ blob: new Blob(['image bytes'], { type: 'image/png' }), mimeType: 'image/png', name: 'page1.png' }]
        }]
    });
    const novel = { id: 'local:image-book' };
    const chapters = [{ novelId: novel.id, chapterId: '0', title: 'Chapter 1', index: 0, html: '', imagePageCount: 1 }];

    await saveImageImport(imported.imageImportToken, novel, chapters, testUserId);

    const pages = await getImagePagesForChapter(novel.id, '0');
    assert.equal(pages.length, 1);
    assert.equal(pages[0].mimeType, 'image/png');
    assert.equal(await pages[0].blob.text(), 'image bytes');

    await deleteNovel(novel.id);
    assert.deepEqual(await getImagePagesForChapter(novel.id, '0'), []);
});

test('marks persisted running jobs as interrupted and deletes novel data together', async () => {
    await init(testUserId);
    await putJob({ id: 'running-job', novelId: 'local:book-1', status: 'running' });
    await putJob({ id: 'completed-job', novelId: 'local:book-1', status: 'completed' });
    await putNovel({ id: 'local:book-1' });
    await putChapter({ novelId: 'local:book-1', chapterId: '1', index: 0 });

    await init(testUserId);
    const jobs = await getAllJobs();
    assert.equal(jobs.find(job => job.id === 'running-job').status, 'interrupted');
    assert.equal(jobs.find(job => job.id === 'completed-job').status, 'completed');

    await deleteNovel('local:book-1');
    assert.deepEqual(await getChaptersForNovel('local:book-1'), []);
    assert.deepEqual(await getAllJobs(), []);
});
