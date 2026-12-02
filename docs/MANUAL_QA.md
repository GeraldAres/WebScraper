# Manual QA checklist

These checks require a real browser and are not covered by the automated test suite. Leave boxes unchecked until a person has run the check and recorded the browser/device and result.

## Responsive layout

- [ ] At 360 px wide, inspect Library, Add Novel, Novel Detail, Reader, and Settings. Confirm there is no horizontal page overflow, clipped primary action, or unusable control.
- [ ] At 768 px wide, inspect the same pages and confirm the mobile navigation and reader chapter drawer remain usable.
- [ ] At 1280 px wide, confirm the persistent sidebar, reader chapter list, and novel metadata/download layout render without overlap.
- [ ] At 1920 px wide, confirm content remains readable and centered rather than stretching across the full viewport.

## Keyboard and accessibility

- [ ] Navigate the app using only the keyboard. Confirm visible focus indicators on navigation, actions, chapter links, and the local-file picker.
- [ ] On a reader page, verify Left/Right moves between saved chapters and does nothing beyond the first/last chapter.
- [ ] On image chapters, verify Left/Right and Previous/Next page controls change pages and cross chapter boundaries correctly; test both reader modes.
- [ ] On a touch device, swipe horizontally on an image chapter in both modes and verify page navigation.
- [ ] On a reader page, press `/` and verify the chapter filter receives focus (on mobile, the chapter drawer opens first).
- [ ] Press Escape in the reader chapter drawer and mobile navigation drawer and verify each closes.
- [ ] Confirm form labels and icon-only button names are announced by the browser's accessibility tree or a screen reader.
- [ ] Confirm import, loading, download, offline, and error status changes are announced appropriately.
- [ ] Enable the operating system's reduced-motion preference and confirm transitions and animations are minimized.
- [ ] Inspect foreground/background contrast in both light and dark themes.

## Import, persistence, and offline behavior

- [ ] Import a representative EPUB under 20 MB and confirm its title, chapter order, and chapters appear in Library, Novel Detail, and Reader.
- [ ] Import a TXT file with chapter headings, then one without headings; confirm both can be read.
- [ ] Import a CBZ containing numbered images in folders and at the archive root; confirm folder grouping, natural page order, and root-image chapter grouping.
- [ ] Import a ZIP with supported images, then try an archive larger than 50 MB compressed, an archive expanding beyond 200 MB, an archive without supported images, and a corrupt archive; confirm clear errors and no partial novel.
- [ ] Open saved image pages offline in single-page and vertical-scroll modes. Delete the imported novel and confirm its image pages are removed.
- [ ] Try an unsupported file, a corrupt EPUB, and a file larger than 20 MB; confirm a clear error appears and no partial novel is added.
- [ ] Cancel the delete confirmation and confirm the novel remains; confirm deletion and verify the novel and saved chapters disappear.
- [ ] Check Settings for storage usage/quota and persistent-storage status. Confirm unavailable browser storage is shown as an error rather than a success state.
- [ ] In Development, resolve `https://demo.local/novels/lantern` and `/orchard`; verify 30 chapters, retry a planned failure, skip another, and use retry-skipped. Confirm the demo is not registered in a Production environment.
- [ ] Resolve a Wikipedia `/wiki/<Title>` article and confirm the section chapters plus title, source URL, and CC BY-SA attribution appear on detail and Reader pages.
- [ ] Confirm Wikisource uses an article `/wiki/<Title>` URL and that robots-denied paths show a clear error without being bypassed.
- [ ] If a generic site is explicitly configured after written permission, verify its selectors and same-host chapters using approved fixture/content; verify an unconfigured or non-allowlisted host is rejected.
- [ ] With the app loaded and saved chapters present, disconnect the network (airplane mode or browser network emulation). Confirm the app shell and saved chapters remain available.
- [ ] While offline, try to resolve a remote novel and download a new remote chapter; confirm the app explains that a connection is required and existing saved chapters remain readable.
- [ ] Install the PWA after a successful online visit, close it, then launch it while offline and verify the installed shell and saved chapters.

## Test record

No real-browser checks are claimed as completed by this checklist. Record the date, browser/version, device or viewport, and outcome here when performed:

| Date | Browser/version and device | Checks completed | Issues |
| --- | --- | --- | --- |
