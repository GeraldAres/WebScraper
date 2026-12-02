const ALLOWED_TAGS = new Set([
    'P', 'H1', 'H2', 'H3', 'H4', 'EM', 'STRONG', 'BR', 'BLOCKQUOTE', 'HR', 'UL', 'OL', 'LI'
]);
const REMOVE_WITH_CONTENT = new Set(['SCRIPT', 'STYLE', 'NOSCRIPT', 'IFRAME', 'OBJECT', 'EMBED', 'SVG', 'LINK', 'META']);
const FIXED_SECTION_SIZE = 12000;
const IMAGE_TYPES = new Map([
    ['.gif', 'image/gif'],
    ['.jpeg', 'image/jpeg'],
    ['.jpg', 'image/jpeg'],
    ['.png', 'image/png'],
    ['.webp', 'image/webp']
]);

export function sanitizeChapterHtml(html, DomParser = globalThis.DOMParser) {
    const document = new DomParser().parseFromString(`<html><body>${html}</body></html>`, 'text/html');
    const body = document.body || document.documentElement;
    sanitizeChildren(body);
    return body.innerHTML.trim() || '<p></p>';
}

function sanitizeChildren(parent) {
    for (const child of Array.from(parent.children)) {
        sanitizeChildren(child);
        if (REMOVE_WITH_CONTENT.has(child.tagName)) {
            child.remove();
        } else if (child.tagName === 'B' || child.tagName === 'I') {
            const replacement = parent.ownerDocument.createElement(child.tagName === 'B' ? 'strong' : 'em');
            replacement.append(...Array.from(child.childNodes));
            child.replaceWith(replacement);
        } else if (!ALLOWED_TAGS.has(child.tagName)) {
            child.replaceWith(...Array.from(child.childNodes));
        } else {
            for (const attribute of Array.from(child.attributes)) {
                child.removeAttribute(attribute.name);
            }
        }
    }
}

export function splitPlainText(text) {
    const normalized = text.replace(/^\uFEFF/, '').replace(/\r\n?/g, '\n').trim();
    if (!normalized) {
        throw new Error('The TXT file is empty.');
    }

    const lines = normalized.split('\n');
    const starts = [];
    for (let index = 0; index < lines.length; index++) {
        if (isChapterHeading(lines[index])) {
            starts.push(index);
        }
    }

    if (starts.length === 0) {
        return splitIntoSections(normalized);
    }

    const chapters = [];
    if (starts[0] > 0 && lines.slice(0, starts[0]).join('\n').trim()) {
        chapters.push({ title: 'Introduction', text: lines.slice(0, starts[0]).join('\n').trim() });
    }

    for (let index = 0; index < starts.length; index++) {
        const from = starts[index];
        const to = index + 1 < starts.length ? starts[index + 1] : lines.length;
        const title = lines[from].trim();
        const content = lines.slice(from + 1, to).join('\n').trim();
        if (content) {
            chapters.push({ title, text: content });
        }
    }

    return chapters.length ? chapters : splitIntoSections(normalized);
}

function isChapterHeading(line) {
    const value = line.trim();
    return /^(?:chapter(?:\s+(?:\d+|[ivxlcdm]+|[a-z]+))?(?:\s*[:.-].*)?|part\s+(?:\d+|[ivxlcdm]+|[a-z]+)(?:\s*[:.-].*)?|book\s+(?:\d+|[ivxlcdm]+|[a-z]+)(?:\s*[:.-].*)?|[ivxlcdm]{1,12}(?:[.: -].*)?)$/i.test(value);
}

function splitIntoSections(text) {
    const sections = [];
    let remaining = text;
    while (remaining.length) {
        let end = Math.min(FIXED_SECTION_SIZE, remaining.length);
        if (end < remaining.length) {
            const boundary = remaining.lastIndexOf('\n', end);
            if (boundary > FIXED_SECTION_SIZE / 2) {
                end = boundary;
            }
        }

        const section = remaining.slice(0, end).trim();
        if (section) {
            sections.push({ title: `Section ${sections.length + 1}`, text: section });
        }
        remaining = remaining.slice(end).trimStart();
    }

    return sections;
}

export async function parseEpubArchive(zip, DomParser = globalThis.DOMParser) {
    const containerFile = zip.file('META-INF/container.xml');
    if (!containerFile) {
        throw new Error('This EPUB is missing its container metadata.');
    }

    const container = parseXml(await containerFile.async('string'), DomParser);
    const opfPath = findByLocalName(container, 'rootfile')[0]?.getAttribute('full-path');
    if (!opfPath) {
        throw new Error('This EPUB does not identify a package document.');
    }

    const opfFile = zip.file(opfPath);
    if (!opfFile) {
        throw new Error('The EPUB package document could not be found.');
    }

    const opf = parseXml(await opfFile.async('string'), DomParser);
    const metadata = findByLocalName(opf, 'metadata')[0];
    const title = findByLocalName(metadata, 'title')[0]?.textContent?.trim();
    if (!title) {
        throw new Error('The EPUB does not contain a title.');
    }

    const author = findByLocalName(metadata, 'creator')[0]?.textContent?.trim() || null;
    const opfDirectory = opfPath.slice(0, opfPath.lastIndexOf('/') + 1);
    const manifest = new Map();
    for (const item of findByLocalName(opf, 'item')) {
        const id = item.getAttribute('id');
        const href = item.getAttribute('href');
        if (id && href) {
            manifest.set(id, {
                path: normalizeZipPath(opfDirectory + decodeURIComponent(href)),
                mediaType: item.getAttribute('media-type') || '',
                properties: item.getAttribute('properties') || ''
            });
        }
    }

    const spine = findByLocalName(opf, 'spine')[0];
    if (!spine) {
        throw new Error('The EPUB does not contain a reading order.');
    }

    const chapters = [];
    for (const itemRef of findByLocalName(spine, 'itemref')) {
        const item = manifest.get(itemRef.getAttribute('idref'));
        if (!item || !/xhtml|html/i.test(item.mediaType)) {
            continue;
        }

        const chapterFile = zip.file(item.path);
        if (!chapterFile) {
            throw new Error(`An EPUB chapter is missing: ${item.path}`);
        }

        const chapterDocument = new DomParser().parseFromString(await chapterFile.async('string'), 'text/html');
        const body = chapterDocument.body || chapterDocument.documentElement;
        const heading = body.querySelector('h1, h2, h3, title')?.textContent?.trim();
        const html = sanitizeChapterHtml(body.innerHTML, DomParser);
        chapters.push({
            title: heading || item.path.split('/').pop().replace(/\.[^.]+$/, ''),
            html
        });
    }

    if (!chapters.length) {
        throw new Error('The EPUB contains no readable chapters.');
    }

    return {
        title,
        author,
        coverUrl: await findCover(zip, metadata, manifest, opfDirectory),
        chapters
    };
}

export async function parseImageArchive(zip, maximumUncompressedBytes = 200 * 1024 * 1024) {
    const collator = new Intl.Collator(undefined, { numeric: true, sensitivity: 'base' });
    const entries = Object.values(zip.files)
        .filter(entry => !entry.dir && IMAGE_TYPES.has(extensionOf(entry.name)))
        .map(entry => ({ entry, path: normalizeArchivePath(entry.name) }))
        .filter(item => !item.path.split('/').some(part => part === '__MACOSX' || part === '.DS_Store'));

    if (!entries.length) {
        throw new Error('This archive contains no supported images. Use JPG, PNG, GIF, or WebP pages.');
    }

    let declaredBytes = 0;
    for (const { entry } of entries) {
        const declaredSize = entry._data?.uncompressedSize;
        if (Number.isSafeInteger(declaredSize) && declaredSize >= 0) {
            declaredBytes += declaredSize;
            if (declaredBytes > maximumUncompressedBytes) {
                throw new Error(`The images expand beyond the ${Math.round(maximumUncompressedBytes / 1024 / 1024)} MB unpacked import limit.`);
            }
        }
    }

    const groups = new Map();
    for (const item of entries) {
        const parts = item.path.split('/');
        const filename = parts.pop();
        const folder = parts.join('/');
        const groupKey = folder ? `folder:${folder}` : `file:${filename}`;
        if (!groups.has(groupKey)) {
            groups.set(groupKey, {
                key: groupKey,
                title: folder ? folder.split('/').pop().replace(/[_-]+/g, ' ') : filename.replace(/\.[^.]+$/, '').replace(/[_-]+/g, ' '),
                entries: []
            });
        }
        groups.get(groupKey).entries.push({ ...item, filename });
    }

    const orderedGroups = [...groups.values()].sort((a, b) => collator.compare(a.title, b.title) || collator.compare(a.key, b.key));
    let totalBytes = 0;
    const chapters = [];
    for (const group of orderedGroups) {
        group.entries.sort((a, b) => collator.compare(a.filename, b.filename));
        const pages = [];
        for (const item of group.entries) {
            const blob = await item.entry.async('blob');
            totalBytes += blob.size;
            if (totalBytes > maximumUncompressedBytes) {
                throw new Error(`The images expand beyond the ${Math.round(maximumUncompressedBytes / 1024 / 1024)} MB unpacked import limit.`);
            }
            const mimeType = IMAGE_TYPES.get(extensionOf(item.filename));
            pages.push({
                blob: new Blob([blob], { type: mimeType }),
                mimeType,
                name: item.filename
            });
        }
        chapters.push({ title: group.title, html: '', imagePageCount: pages.length, pages });
    }

    return { chapters };
}

function extensionOf(path) {
    const dot = path.lastIndexOf('.');
    return dot < 0 ? '' : path.slice(dot).toLowerCase();
}

function normalizeArchivePath(path) {
    const parts = path.replace(/\\/g, '/').split('/');
    if (parts.some(part => part === '..')) {
        throw new Error('This archive contains an unsafe image path.');
    }
    return parts.filter(part => part && part !== '.').join('/');
}

function parseXml(xml, DomParser) {
    const document = new DomParser().parseFromString(xml, 'application/xml');
    if (document.getElementsByTagName('parsererror').length) {
        throw new Error('The EPUB contains invalid XML metadata.');
    }
    return document;
}

function findByLocalName(parent, name) {
    const matches = [];
    const visit = node => {
        if (node.nodeType === 1 && node.localName.split(':').pop() === name) {
            matches.push(node);
        }
        for (const child of Array.from(node.childNodes || [])) {
            visit(child);
        }
    };
    if (parent) {
        visit(parent);
    }
    return matches;
}

async function findCover(zip, metadata, manifest, opfDirectory) {
    const coverId = metadata?.querySelector('meta[name="cover"]')?.getAttribute('content');
    const coverItem = (coverId && manifest.get(coverId))
        || Array.from(manifest.values()).find(item => item.properties.split(/\s+/).includes('cover-image'));
    if (!coverItem) {
        return null;
    }

    const file = zip.file(coverItem.path || normalizeZipPath(opfDirectory + coverItem.href));
    if (!file) {
        return null;
    }

    const bytes = await file.async('uint8array');
    const base64 = bytesToBase64(bytes);
    return `data:${coverItem.mediaType || 'image/jpeg'};base64,${base64}`;
}

function normalizeZipPath(path) {
    const segments = [];
    for (const part of path.replace(/\\/g, '/').split('/')) {
        if (!part || part === '.') {
            continue;
        }
        if (part === '..') {
            segments.pop();
        } else {
            segments.push(part);
        }
    }
    return segments.join('/');
}

function bytesToBase64(bytes) {
    let binary = '';
    const chunkSize = 0x8000;
    for (let offset = 0; offset < bytes.length; offset += chunkSize) {
        binary += String.fromCharCode(...bytes.subarray(offset, offset + chunkSize));
    }
    return globalThis.btoa(binary);
}
