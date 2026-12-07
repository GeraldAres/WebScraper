import JSZip from 'jszip';
import { parseEpubArchive, parseImageArchive, sanitizeChapterHtml, splitPlainText } from './local-import-core.js';
import { init, putImportedNovel } from './offline-db.js';

const bindings = new WeakMap();
const imageImports = new Map();
let nextImageImportToken = 1;

export async function parseFile(
    file,
    maximumBytes,
    maximumImageBytes = maximumBytes,
    maximumUncompressedImageBytes = 200 * 1024 * 1024
) {
    if (!file) {
        throw new Error('Choose an EPUB, TXT, CBZ, or ZIP file.');
    }

    const extension = file.name.toLowerCase().slice(file.name.lastIndexOf('.'));
    const isImageArchive = extension === '.cbz' || extension === '.zip';
    const maximumFileBytes = isImageArchive ? maximumImageBytes : maximumBytes;
    if (file.size > maximumFileBytes) {
        throw new Error(`This file is larger than the ${Math.max(1, Math.ceil(maximumFileBytes / 1024 / 1024))} MB import limit.`);
    }

    if (extension === '.txt') {
        const text = await file.text();
        const chapters = splitPlainText(text).map(chapter => ({
            title: chapter.title,
            html: sanitizeChapterHtml(`<h2>${escapeHtml(chapter.title)}</h2>${paragraphsHtml(chapter.text)}`)
        }));
        return { title: file.name.slice(0, -4) || 'Imported text', author: null, coverUrl: null, chapters };
    }
    if (extension !== '.epub' && !isImageArchive) {
        throw new Error('Unsupported file type. Choose an EPUB, TXT, CBZ, or ZIP of images.');
    }

    let zip;
    try {
        zip = await JSZip.loadAsync(file);
    } catch {
        throw new Error(isImageArchive
            ? 'This image archive is corrupt or is not a valid ZIP file.'
            : 'This EPUB is corrupt or is not a valid EPUB archive.');
    }

    if (isImageArchive) {
        const parsed = await parseImageArchive(zip, maximumUncompressedImageBytes);
        return {
            title: file.name.slice(0, file.name.lastIndexOf('.')) || 'Imported images',
            author: null,
            coverUrl: null,
            isImageImport: true,
            chapters: parsed.chapters
        };
    }

    const book = await parseEpubArchive(zip);
    return {
        ...book,
        chapters: book.chapters.map(chapter => ({
            ...chapter,
            html: sanitizeChapterHtml(chapter.html)
        }))
    };
}

export function prepareImageImportForInterop(imported) {
    if (!imported?.isImageImport || !Array.isArray(imported.chapters)) {
        throw new Error('The image import data is invalid.');
    }

    const token = `image-import-${Date.now()}-${nextImageImportToken++}`;
    imageImports.set(token, imported.chapters.map(chapter => chapter.pages));
    return {
        title: imported.title,
        author: imported.author,
        coverUrl: imported.coverUrl,
        isImageImport: true,
        imageImportToken: token,
        chapters: imported.chapters.map(chapter => ({
            title: chapter.title,
            html: '',
            imagePageCount: chapter.imagePageCount
        }))
    };
}

export async function saveImageImport(token, novel, chapters, userId) {
    const chapterPages = imageImports.get(token);
    if (!chapterPages || chapterPages.length !== chapters.length) {
        throw new Error('The imported image pages are no longer available. Select the archive again.');
    }

    const imagePages = [];
    for (let chapterIndex = 0; chapterIndex < chapters.length; chapterIndex++) {
        const chapter = chapters[chapterIndex];
        const pages = chapterPages[chapterIndex];
        if (!Array.isArray(pages) || pages.length !== chapter.imagePageCount) {
            throw new Error('The imported image pages do not match the chapter list.');
        }
        pages.forEach((page, pageIndex) => {
            imagePages.push({
                novelId: novel.id,
                chapterId: chapter.chapterId,
                pageIndex,
                mimeType: page.mimeType,
                name: page.name,
                blob: page.blob
            });
        });
    }

    await init(userId);
    await putImportedNovel(novel, chapters, imagePages);
    imageImports.delete(token);
}

export function discardImageImport(token) {
    imageImports.delete(token);
}

export function attachImportUi(input, dropZone, dotnetReference, maximumBytes, maximumImageBytes = maximumBytes) {
    detachImportUi(input);
    let processing = false;
    const processFile = async file => {
        if (!file || processing) {
            return;
        }
        processing = true;
        try {
            await dotnetReference.invokeMethodAsync('OnImportStarted');
            const parsed = await parseFile(file, maximumBytes, maximumImageBytes);
            const imported = parsed.isImageImport ? prepareImageImportForInterop(parsed) : parsed;
            await dotnetReference.invokeMethodAsync('OnImportCompleted', imported);
        } catch (error) {
            await dotnetReference.invokeMethodAsync('OnImportFailed', error instanceof Error ? error.message : 'The file could not be imported.');
        } finally {
            processing = false;
            input.value = '';
        }
    };

    const onChange = () => processFile(input.files?.[0]);
    const onDragOver = event => {
        event.preventDefault();
        dropZone.classList.add('import-drop-active');
    };
    const onDragLeave = event => {
        if (!dropZone.contains(event.relatedTarget)) {
            dropZone.classList.remove('import-drop-active');
        }
    };
    const onDrop = event => {
        event.preventDefault();
        dropZone.classList.remove('import-drop-active');
        processFile(event.dataTransfer?.files?.[0]);
    };

    input.addEventListener('change', onChange);
    dropZone.addEventListener('dragover', onDragOver);
    dropZone.addEventListener('dragleave', onDragLeave);
    dropZone.addEventListener('drop', onDrop);
    bindings.set(input, () => {
        input.removeEventListener('change', onChange);
        dropZone.removeEventListener('dragover', onDragOver);
        dropZone.removeEventListener('dragleave', onDragLeave);
        dropZone.removeEventListener('drop', onDrop);
    });
}

export function detachImportUi(input) {
    const cleanup = bindings.get(input);
    if (cleanup) {
        cleanup();
        bindings.delete(input);
    }
}

function paragraphsHtml(text) {
    return text.split(/\n\s*\n/).map(block => block.trim()).filter(Boolean)
        .map(block => `<p>${escapeHtml(block).replace(/\n/g, '<br>')}</p>`).join('');
}

function escapeHtml(text) {
    return text.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');
}
