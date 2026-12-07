import { copyFile, mkdir } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const clientRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const fontFiles = [
    ['lora/files/lora-latin-400-normal.woff2', 'lora-regular.woff2'],
    ['lora/files/lora-latin-600-normal.woff2', 'lora-semibold.woff2'],
    ['inter/files/inter-latin-400-normal.woff2', 'inter-regular.woff2'],
    ['inter/files/inter-latin-500-normal.woff2', 'inter-medium.woff2'],
    ['inter/files/inter-latin-600-normal.woff2', 'inter-semibold.woff2'],
    ['inter/files/inter-latin-700-normal.woff2', 'inter-bold.woff2']
];

const target = resolve(clientRoot, 'wwwroot', 'fonts');
await mkdir(target, { recursive: true });

for (const [source, destination] of fontFiles) {
    await copyFile(
        resolve(clientRoot, 'node_modules', '@fontsource', source),
        resolve(target, destination)
    );
}

await copyFile(
    resolve(clientRoot, 'node_modules', '@fontsource', 'lora', 'LICENSE'),
    resolve(target, 'lora-OFL.txt')
);
await copyFile(
    resolve(clientRoot, 'node_modules', '@fontsource', 'inter', 'LICENSE'),
    resolve(target, 'inter-OFL.txt')
);
