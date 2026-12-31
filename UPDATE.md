# Updates

## 2026-12-31 (2026.12.31.1)

- **The look matches WB Tunes.** The window is neutral instead of taking a tint from the video, the area around the picture stays dark in both themes, and Preferences > Appearance now says Tint color and has a preview. Your saved theme and color are kept.

## 2026-12-29 (2026.12.29.2)

- **VideoTrimmer no longer forgets where its windows were, or its theme and accent color, when another program briefly holds the file they are kept in**, as a backup or virus scanner can. It now tries again for a moment before giving up.
- If the file stays busy for longer, VideoTrimmer opens with its usual position and look for now and leaves what you saved alone. A window's new place is saved only if you move or resize it, and VideoTrimmer says so if it couldn't read your preferences. Opening **Preferences** brings your saved look back once the file is free.
- The FFmpeg notes that come with VideoTrimmer now link to the exact build and its source code, because the original download page is gone.

## 2026-12-29 (2026.12.29.1)

- **VideoTrimmer has a help window.** Press `F1` or choose **Help > VideoTrimmer Help**. It explains every part of the app in plain words, can be searched, and works without an internet connection. It follows the dark or light theme and reopens with the position and size you left it.
- **The Help menu matches WB Tunes.** It also has **Frequently asked questions**, **Keyboard shortcuts**, **Report a problem**, **What's new**, **VideoTrimmer on GitHub** and **Warm Butter Design website**. Checking for updates stays in the same menu.
- **Report a problem** opens a new GitHub issue in your browser with your VideoTrimmer and Windows versions filled in. Nothing is sent until you submit it there.
- `F1` used to open the shortcuts sheet. That sheet is now at **Help > Keyboard shortcuts**.
- **About VideoTrimmer** now also shows the copyright, the license and where to find VideoTrimmer online.
- The README and the sales sheet no longer describe things that VideoTrimmer doesn't do, such as a shortcut for every action.

## 2026-12-28 (2026.12.28.3)

- **Checking for updates now answers in a window**, the same one as in the other Warm Butter apps: up to date, a new version, or why the check failed, with a link to the release notes. Before, some answers were notices in the corner of the picture. Checks VideoTrimmer does by itself are as quiet as before.
- **Updates download while you keep working.** VideoTrimmer asks before it closes to install, instead of closing as soon as the download ends, and waits for an export to finish. Choosing the download in the **Help** menu shows how far it is and can cancel it.
- A slow check says that it is running and can be canceled.

## 2026-12-28 (2026.12.28.2)

- The Start menu shortcut is now in a **WarmButter** folder, alongside the other Warm Butter apps. Updating removes the old top-level shortcut.
- **New title bar, matching WB Tunes and Spreadshot.** It has two rows: the app's name, the open project and video, their details, **Open**, a Preferences gear and the window buttons in the first, and the **File**, **Edit** and **Help** menus in the second. The picture is 16 pixels shorter at the smallest window size, which hasn't changed.
- Fixed the arrow keys moving the playhead, instead of moving between the menus, after `Alt` was pressed with a video open.
- Versions are now numbered YYYY.MM.DD.#, without a zero in front of the day's count. The update check reads both forms.
- Packaging: each successful build removes older Setup files, portable zips and portable folders from `artifacts`. Published releases and installed copies are not touched.

## 2026-12-28 (2026.12.28.01)

- **Settings is now Preferences** (**Edit** menu or `Ctrl+,`), with its sections down the left side as in WB Tunes. **OK** or `Enter` keeps the changes; **Cancel** or `Esc` puts the saved look back.
- Buttons, fields, dropdowns, segmented controls, tooltips, the progress bar and the keyboard focus ring match WB Tunes, and the main panels have the same 12-pixel corners.
- Questions appear in the app's own dialogs instead of Windows message boxes, with the main button at the right. The main button names what it does, such as **Replace**, **Save** or **Update**.
- **Windows remember where they were.** The main window and Preferences reopen with their last position, size and maximized state, and the shortcuts sheet with its position. A window whose monitor is gone or has changed is fitted onto one that is there. Before, every window opened at its default size in the center.
- Results and problems pop up over the bottom right of the picture instead of in the status strip or a message box. News goes away after 8 to 30 seconds; problems and finished exports stay until dismissed.
- Fixed a false "No preview frames could be created" message when the filmstrip was rebuilt while still loading.

## 2026-12-02 (2026.12.02.02)

- **Smaller installer, shared with the other Warm Butter apps.** Setup is about 67 MB instead of 114 MB. Installed copies now share two things with the other installed Warm Butter apps instead of carrying their own:
  - **FFmpeg** (the same pinned 9.0.2 GPL build) is installed into `C:\Program Files\WarmButter\_Common\FFmpeg\9.0.2-btbn-2026-10-27`. Windows counts the apps using it, so reinstalling or updating doesn't count VideoTrimmer twice, and uninstalling the last app that uses it removes it.
  - **The Microsoft .NET 8 Desktop Runtime.** VideoTrimmer is installed framework-dependent. Setup downloads the runtime from Microsoft and installs it first when it is missing (also during a silent self-update), and stops with a download link if that fails.
- Updating from an earlier release removes the old bundled .NET runtime files and the `tools` FFmpeg folder from `C:\Program Files\WarmButter\VideoTrimmer`. Settings in `%LOCALAPPDATA%\VideoTrimmer` are untouched.
- VideoTrimmer looks for FFmpeg in the shared folder first, then beside itself, in its `tools` folder, and on `PATH`.
- The portable zip is unchanged in what it needs: it stays self-contained, with FFmpeg in `tools\`. Its `FFmpeg-BUILD.txt` now matches the shared folder's.
- `build.ps1` builds the portable copy and the installer payload separately, checks both with `--check`, and uses the new `--find-ffmpeg` to confirm which FFmpeg each one finds. `--check` also covers the FFmpeg lookup order.

## 2026-12-02 (2026.12.02.01)

- The title bar shows the real app icon instead of the scissors glyph.
- New README screenshots, taken from the Blender Foundation's short film *Tears of Steel* (CC BY 3.0) in place of test patterns.
- Added a six-page sales sheet, `docs/sales/VideoTrimmer-Sales-Sheet.pdf`, rebuilt with `python docs/sales/build_sales_sheet.py`.

## 2026-11-15 (2026.11.15.09)

- Dark menus use the app's colors for all highlighted and pressed states, with contrast checks.
- Opening a project no longer lets an unmatched mouse release activate the empty window's Open prompt. That prompt is disabled while metadata loads.
- HDR/Dolby Vision tone mapping now reaches the main preview, filmstrip, segment thumbnails and playback. Previews resize before tone mapping.
- Fixed a severe same-container export stall on movies with an attached poster: exact exports select the main video and copy subtitle/font streams separately. Every mapped audio track still becomes stereo AAC.
- Exact exports cap input reads as well as output duration, preventing sparse subtitle streams from reading beyond the cut. Progress follows encoded video frames rather than subtitle timestamps.
- Exact export now offers **Size → Up to 1080p (faster)** alongside **Source resolution**. Resizing runs before tone mapping where possible. Balanced uses x264 veryfast at the same CRF 23; High retains its slower CRF 18 setting.
- Validated the supplied two-cut network project with real HDR preview/playback and full exports. See `docs/export-performance.md` for the HandBrake comparison and measured causes.

## 2026-11-15 (2026.11.15.08)

- HDR/PQ and HLG exports automatically use exact-frame re-encoding to SDR BT.709. The CPU pipeline uses FrameGrabber's linear-light Mobius tone map. Dolby Vision uses libplacebo when available; CPU fallback is limited to compatible HDR10/HLG base layers.
- Every exported audio track is folded down to stereo AAC at 192 kbps, including Fast video copy. The audio-copy toggle is replaced by an explicit output label.
- Status and progress now have a full-width strip below the timeline, with a separate progress bar and percentage. The title bar has more room for file details; Cancel stays beside Export.
- Exports still seek before opening each input, decoding only the selected sections and their keyframe lead-in. Missing stream color tags trigger a bounded check of eight opening video packets.
- Build checks require the HDR filters. ZIP entries use forward slashes.

## 2026-11-15 (2026.11.15.07)

- **Menu bar:** **File**, **Edit** and **Help** menus in the title bar replace the **⋯** button. File has **New**, **Open video…**, **Open project…**, **Save project**, **Save project as…**, **Export…** and **Exit**; Edit has **Undo**, **Redo**, the segment commands and **Settings…**; Help has the shortcuts, updates and About. `Alt` and the underlined letters reach them from the keyboard.
- **Undo and redo** (`Ctrl+Z`, `Ctrl+Y`) for every change to the segments.
- **Projects:** the saved segment list from 2026.11.15.06 is now a project. **Save project** writes back to the file it came from, the title bar shows the project's name with a dot while there are unsaved changes, and VideoTrimmer asks before throwing changes away. **New** (`Ctrl+N`) closes the video.

## 2026-11-15 (2026.11.15.06)

- **Exports no longer fail on videos with data tracks.** An MP4 carrying a timecode or scene-description track stopped with "Conversion failed!" in both modes, because FFmpeg cannot write those tracks back. Exports that keep the container now leave data tracks out, as conversions already did.
- **Save and import the segment list.** **Save segments…** in the ⋯ menu (`Ctrl+S`) writes the segments to a JSON file with the video's path. **Import segments…** (`Ctrl+Shift+O`, or drop the file on the window) opens that video and restores them; if the video has moved, they go onto the one that is open.

## 2026-11-15 (2026.11.15.05)

- **Exact frames exports start at once.** They used to decode (and, with burn-in, draw subtitles on) everything from the start of the video up to the cut before writing anything, so a cut half an hour in sat at 0% for a long time. They now seek straight to the cut and still land on the chosen frame, and the progress bar moves from the start. Exports of several segments do the same, one seek per segment.
- **Fit** (or `0`) fills the timeline with the selected segment, or with every picked segment, instead of always showing the whole video. Press it again to see the whole video.

## 2026-11-15 (2026.11.15.04)

- **Settings** (**⋯** menu or `Ctrl+,`): choose a **light or dark theme** and one of seven **accent colors** (Butter, Graphite, Sky, Mint, Rose, Violet, Coral), the same set as WB Tunes. Each choice shows across the app at once; **OK** keeps it and **Cancel** puts the saved look back. Settings are kept in `%LOCALAPPDATA%\VideoTrimmer\settings.json`.
- The light theme draws thin accent lines in a deeper shade so they show on the pale window. Labels on the accent switch between near-black and white, whichever reads better. What sits on the video itself (cut shading, the IN/OUT tags, the playhead) looks the same in both themes.
- The default accent, Butter, is WB Tunes' butter yellow, a touch lighter than the earlier amber.
- `--check` now confirms every accent's label contrast (at least 4.5:1) in both themes and covers reading and writing the settings file. `--render` also pictures the Settings dialog and the light theme.

## 2026-11-15 (2026.11.15.03)

- **One title bar:** the window's own caption is gone; the top bar is the title bar, with minimize, maximize and close at its right. Drag it (or the file name and status) to move the window, double-click it to maximize, and hover maximize for Windows 11's snap layouts. Resizing, snapping and the shadow are still Windows' own.
- **Fast copy into another container** checks the codecs first. When the video or audio can't be copied into MP4 or MOV (WMV3 or TrueHD, say), the panel names them and Export waits for Exact frames, instead of FFmpeg failing partway. With Exact frames and Copy original, the same goes for the audio. A failed export no longer leaves a half-written file.
- Converting to MP4 or MOV now says when the source's picture subtitles are left out.
- Typing another video extension in the save dialog replaces it (`clip.mkv` with MP4 chosen saves `clip.mp4`) instead of doubling it.
- **Thumbnails:** a segment with one end off screen anchors the end in view, and a segment narrower than a thumbnail shows the left half of its in frame and the right half of its out frame.
- The dock's position readout drops the word "frame", then the edit position, when it doesn't fit; its tooltip has the full text.
- The tinted backdrop is half the window's size and is rebuilt once a resize ends, not on every step of it.
- Screen readers can list and pick the options of Fast copy / Exact frames and Quality.
- The exact preview still seeks close to the frame first, so on a long video it decodes two seconds instead of everything before it.
- `--render <folder>` saves pictures of the window in its main states. `--check` now covers codec fit, save names, still seeking and anchored thumbnails.

## 2026-11-15 (2026.11.15.02)

- **New look:** a dark window that takes a muted tint from the current frame, with translucent panels over it. The tint is refreshed once the still settles, never during playback or a drag. The native title bar is recolored to match.
- **Top bar:** the file, its details and the status share one bar with **Open** and a **⋯** menu (Open, Keyboard shortcuts, updates, About). The status bar is gone; the **⋯** button gets a dot when an update is available. `F1` lists every shortcut.
- **Dock:** **Split** and **New segment** moved from the sidebar to the bar under the preview, beside the playhead they act on. Transport and zoom buttons are drawn icons.
- **Sidebar:** the three cards are one panel. Fast copy / Exact frames and Quality are segmented controls, Copy original is a switch, and Subtitles is a dropdown. The Export button fills as the progress bar while an export runs.
- **Output format:** export as the source's container, MP4, MKV or MOV. A conversion carries the video, the audio and the subtitle tracks the new container can hold (text subtitles become mov_text in MP4 and MOV; picture subtitles are left out there). If a stream cannot be copied into the new container, the app says so and points to Exact frames.
- **Thumbnails** keep the video's aspect ratio instead of being cropped top and bottom. The selected segment shows its own thumbnails, from its in frame at the left handle to its out frame at the right.
- **Handles and cuts:** both trim handles use the one amber accent, and cut regions are hatched in neutral gray. Red and green no longer mark out and in.
- **Overview bar:** the thumb never shrinks below 28 pixels on a long, zoomed-in video; dragging it still covers the whole clip, and clicking the bar jumps there. A timecode ruler runs under the filmstrip.
- `--check` now covers the container-conversion arguments.

## 2026-11-15 (2026.11.15.01)

- **Burn in subtitles:** when the video has subtitle tracks, Exact frames offers **Burn in subtitles** (a menu picks the track when there are several). Text subtitles are drawn with libass, using fonts carried in the file; Blu-ray, DVD and DVB picture subtitles are overlaid. It works for one clip, stitched segments and separate files, and the burned file leaves out the subtitle streams. The file info line shows how many subtitle tracks the video has.
- The audio waveform is turned off for now: reading it demuxed the whole file, which on a large MKV meant reading every byte of it, even during an export. When it is turned back on, an export pauses the read and it picks up afterwards where it stopped.
- `--check` now covers subtitle burn-in arguments, filter-path escaping and subtitle track probing.

## 2026-11-09 (2026.11.09.06)

- The installer now installs to `C:\Program Files\WarmButter\VideoTrimmer` and removes the earlier `Program Files\VideoTrimmer` copy.

## 2026-11-09 (2026.11.09.05)

- The status bar now has a clearly labeled **Check for updates** button, with keyboard access. A newer release without an installer is reported as an error instead of saying the app is up to date.

## 2026-11-09 (2026.11.09.04)

- Multi-select in the Segments list: `Ctrl`+click, `Shift`+click, `Ctrl+A`, and `Esc` to clear. With two or more selected, Export saves only those, stitched or as separate files. The button reads **Export N selected…** and the list header shows the selected count and length.
- Selected segments get a ✓ in the list and a solid outline on the filmstrip.
- `--check` now covers the selection rules.

## 2026-11-09 (2026.11.09.03)

- A single click inside a kept segment on the filmstrip selects it. Double-click is no longer needed.
- Exporting more than one segment asks whether to **stitch them into one video** or **save each segment as a separate file** (`name_01`, `name_02`, …).
- Separate files follow the segments as drawn, so splitting a video at a few points and saving separate files breaks it into parts.
- Before writing separate files, the export asks whether to replace any that already exist. Canceling keeps the files already finished and removes the one in progress.

## 2026-11-09 (2026.11.09.02)

- Removed scene-change and silence detection, the markers, and snapping. The waveform stays.
- Timeline zoom: Ctrl+wheel around the pointer, `+` / `-` / `0`, and the transport's zoom buttons. A zoomed timeline shows an overview bar for panning and fetches thumbnails for the visible range.
- Play the edit: a transport under the preview plays the kept segments back to back with audio (NAudio). ⏮ / ⏭ and `,` / `.` skip between cuts. `Space` or a click on the preview toggles playback.
- New layout modeled on FrameGrabber: a sidebar with a **Segments** list (in, out, length, position in the export), a **Selected segment** in/out editor, and the **Export** panel.
- **Reset** returns to one segment covering the whole video. The window title and dialogs now say "VideoTrimmer".
- The repository is public, so update checks no longer need a GitHub token.

## 2026-11-09 (2026.11.09.01)

- **Multi-cut:** the timeline holds several kept segments. `S` splits at the playhead, `N` starts a new segment, and `Delete` removes the active one. A segment strip lists them as chips and shows the kept and cut totals. Cut regions are dimmed and hatched.
- Multi-segment export: fast copy copies each part and joins them with the concat demuxer. Exact frames uses one `trim`/`atrim` + `concat` re-encode. A single segment keeps the previous arguments exactly.
- **Smart timeline:** a waveform lane under the filmstrip, with silence spans (-40 dBFS, at least 0.4 s) and `scdet` scene changes found in the background. Handles snap to them, Ctrl overrides, and there is a **Snap to cuts** toggle. `,` and `.` jump between them.
- Installer: `build-installer.ps1` builds an Inno Setup installer for `C:\Program Files\WarmButter\VideoTrimmer`, with a pinned GPL FFmpeg (libx264), a Start menu entry, and an **Open with** registration. `-Install` and `-Release` install it or publish it to GitHub.
- Auto-update: the status bar's version button checks GitHub releases at startup and every six hours. It downloads and verifies the Setup.exe, installs after VideoTrimmer exits, and reopens the same video.
- Versioning: `<Version>` in the project (YYYY.MM.DD.##) is the single source. Added an app icon.
- `--check` now also covers segment merging, export plans, silence detection, scdet parsing, and release parsing.

## 2026-11-03

- Refactored the app into focused modules: `Theme`, `TimeMath`, `TimelineControl`, `UiControls`, and `FfmpegRunner`.
- Rebuilt the UI with a dark theme, custom controls, a filmstrip with in/out handles, and a preview that fills the free window space.
- Added keyboard and mouse shortcuts for setting points, stepping frames, sliding the selection, and nudging edges.
- Export shows progress and can be canceled. Fast-copy and exact-frame modes remain available.
- Accept a video path on the command line at startup. Added a `--check` self-test for timecode and frame math.
- Enabled Per-Monitor V2 high-DPI awareness.
- Updated the README feature and control docs to match the current UI.
- Still capture pipes JPEG from FFmpeg to memory (no temp files). Preview cache keys include frame width.
- Filmstrip cache keeps only the current strip size and clears release tracking on media change.
- Timeline paint uses bilinear scaling, cached brushes/pens, source-crop draws without per-slot clipping, and batched invalidates while thumbs load.
- Dispose replaced cancellation sources; skip in/out text-box writes while dragging the timeline; launch FFmpeg/FFprobe with `ArgumentList` instead of quoted argument strings.
- Extracted `MediaProbe`, `StillCapture`/`FrameCache`, `FilmstripService`, and `ExportService` from `MainForm`.
- Centralized Fast copy / Exact frames titles and explanations in `ExportModeCopy`.
- `FrameCache` tracks the live preview via `SetShown` so replace/trim cannot dispose it; covered by `--check`.
- Exact export adds High / Balanced / Small quality presets (CRF + x264 preset) and optional copy-audio; fast copy unchanged.

## 2026-10-19

- Prepared the source project for the private GitHub repository.
- Added repository and build documentation, plus ignore rules for generated output and the local sample clip.
- Documented that FFmpeg and FFprobe are local runtime dependencies and are not stored in Git because each executable exceeds GitHub's 100 MB regular file limit.
- The app supported drag-and-drop or browse-to-open, timeline thumbnails, frame/timecode entry, stream-copy export, and an optional exact-frame re-encode mode.

## Packaging notes

The current source targets Windows and .NET 8 WinForms. Releases are built with `build-installer.ps1` (see the README's Releases section) into `artifacts\` (gitignored): a framework-dependent Setup.exe that installs the shared FFmpeg and checks for the .NET 8 Desktop Runtime, and (with `-Zip`) a self-contained portable zip with FFmpeg in `tools\`. The older portable single-file build still works and is staged under `publish\win-x64\` with `ffmpeg.exe` and `ffprobe.exe` beside `VideoTrimmer.exe` (that folder is gitignored).

```powershell
dotnet publish .\VideoTrimmer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish\win-x64
Copy-Item .\tools\ffmpeg.exe, .\tools\ffprobe.exe .\publish\win-x64\ -Force
```

GitHub releases are published from a local machine with `build-installer.ps1 -Release`; there is no CI release workflow.
