# User guide

Leaflight Reader saves remote works and locally imported files in this browser so chapters remain available offline. Sign in to sync text libraries and bookmarks through Supabase, or continue as a guest. Gutenberg and Wikisource host public-domain works; Wikipedia articles are licensed under CC BY-SA 4.0 and include attribution in the app.

## Add a novel

1. Open **Add Novel**.
2. To look up an online work, paste a Gutenberg or Wikisource work URL, or a Wikipedia article URL under `/wiki/`, then choose **Look up novel**. Looking up an online work requires a connection. Wikisource and Wikipedia use article HTML pages; requests are still subject to robots.txt.
3. To import a text book, choose an `.epub` or `.txt` file, or drop it in the import area. The file must be no larger than 20 MB. EPUB chapters follow the package reading order; TXT files split at recognized chapter/part/book headings and otherwise use fixed-size sections.
4. To import your own image chapters, choose a `.cbz` or `.zip` file. Archives may be up to 50 MB compressed and 200 MB unpacked. JPG, PNG, GIF, and WebP files are supported. Images in each folder form one chapter; each image at the archive root forms a chapter of its own. Pages are naturally sorted (for example, page2 before page10).
5. Local files are parsed in the browser and are not uploaded to the scraping server. EPUB/TXT text chapters can sync to Supabase after sign-in. Image page Blobs remain in IndexedDB on this device.

In Development, two local demo books are available at `https://demo.local/novels/lantern` and `https://demo.local/novels/orchard`. The fixtures each contain 30 chapters and include planned fetch failures for testing retry, skip, and retry-skipped. The demo source is unavailable in production.

## Save and read chapters

For an online work, select a chapter and download it, choose a chapter range, or download all chapters. The app reports download progress and any chapters that could not be fetched. Local imports have all parsed chapters saved immediately.

Open a saved work from **Library**, then open a saved chapter. The Reader offers Previous/Next controls and a chapter list. On desktop the chapter list stays beside the text; on small screens open it from the **Chapters** button. Keyboard shortcuts on a Reader page:

- **Left Arrow / Right Arrow**: previous / next saved chapter; for image chapters, previous/next page (and the adjacent chapter at page boundaries).
- **/**: focus the chapter filter (opens the chapter drawer on mobile).
- **Escape**: close an open chapter drawer.

Image chapters have **Single page** and **Vertical scroll** modes. In single-page mode, horizontal touch swipes move between pages.

Reading progress and chapter scroll position are saved locally. Signed-in reading progress syncs across devices using last-write-wins timestamps. Reader bookmarks and notes are available when signed in and online.

## Library, settings, and offline use

The Library shows local books and the signed-in cloud library. Use the Settings account panel to create an account or sign in with email and password; if email confirmation is enabled, confirm the address before signing in. **Continue as guest** keeps all features that do not require a cloud account. Settings shows the sync state, lets you retry, and provides sign-out. Choose **Delete** and confirm to remove a novel and its chapters locally and from the cloud; offline deletions are queued until the next successful sync.

The app shell and chapters already stored in IndexedDB can be used offline after a successful online visit. Looking up a remote work and downloading new remote chapters require a network connection. Local EPUB/TXT/CBZ/ZIP imports do not require one. Settings shows estimated browser storage use, quota, persistent-storage status, and a warning when use reaches 80% of the reported quota. Install the PWA from the browser's install prompt for a standalone app experience; installation and service-worker support require a secure context (HTTPS, or localhost).

IndexedDB is the offline cache. Signed-in text libraries are stored in the user's Supabase account and can be restored by signing in on another browser. Clearing browser/site data removes the local cache, but synced text content can be downloaded again after signing in. Image archive page data is device-local and is not synced. There is no export or recovery service for unsynced local data.

## Supported sources and content

Remote requests are host-allowlisted and subject to robots.txt, DNS/private-address checks, and per-host rate limits. The optional generic article source is disabled until a site is explicitly configured. Only add a site after receiving the owner's written permission for automated personal use; record that permission in the required `permissionNote` field and separately add the host to the allowlist. The generic source does not scrape images.

The app does not support paywalls, protected content, image scraping from remote sites, or uploading imported image pages.
