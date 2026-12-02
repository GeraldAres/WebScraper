# User guide

Web Novel Offline Reader saves remote works and locally imported files in this browser so saved chapters can be read offline. Gutenberg and Wikisource host public-domain works; Wikipedia articles are licensed under CC BY-SA 4.0 and include attribution in the app.

## Add a novel

1. Open **Add Novel**.
2. To look up an online work, paste a Gutenberg or Wikisource work URL, or a Wikipedia article URL under `/wiki/`, then choose **Look up novel**. Looking up an online work requires a connection. Wikisource and Wikipedia use article HTML pages; requests are still subject to robots.txt.
3. To import a text book, choose an `.epub` or `.txt` file, or drop it in the import area. The file must be no larger than 20 MB. EPUB chapters follow the package reading order; TXT files split at recognized chapter/part/book headings and otherwise use fixed-size sections.
4. To import your own image chapters, choose a `.cbz` or `.zip` file. Archives may be up to 50 MB compressed and 200 MB unpacked. JPG, PNG, GIF, and WebP files are supported. Images in each folder form one chapter; each image at the archive root forms a chapter of its own. Pages are naturally sorted (for example, page2 before page10).
5. Local files are parsed in the browser and are not uploaded to the server. Image page Blobs are stored in IndexedDB.

In Development, two local demo books are available at `https://demo.local/novels/lantern` and `https://demo.local/novels/orchard`. The fixtures each contain 30 chapters and include planned fetch failures for testing retry, skip, and retry-skipped. The demo source is unavailable in production.

## Save and read chapters

For an online work, select a chapter and download it, choose a chapter range, or download all chapters. The app reports download progress and any chapters that could not be fetched. Local imports have all parsed chapters saved immediately.

Open a saved work from **Library**, then open a saved chapter. The Reader offers Previous/Next controls and a chapter list. On desktop the chapter list stays beside the text; on small screens open it from the **Chapters** button. Keyboard shortcuts on a Reader page:

- **Left Arrow / Right Arrow**: previous / next saved chapter; for image chapters, previous/next page (and the adjacent chapter at page boundaries).
- **/**: focus the chapter filter (opens the chapter drawer on mobile).
- **Escape**: close an open chapter drawer.

Image chapters have **Single page** and **Vertical scroll** modes. In single-page mode, horizontal touch swipes move between pages.

Reading progress is stored with the novel in this browser and shown in the Library.

## Library, settings, and offline use

The Library shows novels saved on this device. Choose **Delete** and confirm to remove a novel and its chapters from this browser. Settings shows the browser's estimated storage use and quota, and whether persistent storage was granted. Browsers can deny persistent storage or evict site data under storage pressure.

The app shell and chapters already stored in IndexedDB can be used offline after a successful online visit. Looking up a remote work and downloading new remote chapters require a network connection. Local EPUB/TXT/CBZ/ZIP imports do not require one. Settings shows estimated browser storage use, quota, persistent-storage status, and a warning when use reaches 80% of the reported quota. Install the PWA from the browser's install prompt for a standalone app experience; installation and service-worker support require a secure context (HTTPS, or localhost).

All library data is local to the browser profile and site origin. Clearing browser/site data, using another browser or device, or losing the browser profile can remove access to saved novels. There is no account, cloud sync, export, or recovery service.

## Supported sources and content

Remote requests are host-allowlisted and subject to robots.txt, DNS/private-address checks, and per-host rate limits. The optional generic article source is disabled until a site is explicitly configured. Only add a site after receiving the owner's written permission for automated personal use; record that permission in the required `permissionNote` field and separately add the host to the allowlist. The generic source does not scrape images.

The app does not support accounts, paywalls, protected content, image scraping from remote sites, or non-local storage.
