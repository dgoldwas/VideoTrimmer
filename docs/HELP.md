# VideoTrimmer Help

The complete guide to VideoTrimmer. The same text is inside the app, where it can be searched and works without the internet: press **F1** or choose **Help → VideoTrimmer Help**.

## Start here

### Get started

VideoTrimmer cuts the parts you don't want out of a video and saves the rest as a new file. Your original video is never changed.

1. Open a video: drop it on the window, or click **Open a video**.
2. Drag the two handles on the filmstrip to where the part you want begins and ends.
3. Press `Space` to play what will be kept.
4. Click **Export…**, choose a name, and save.

That is all a simple trim needs. To cut something out of the middle, see [Cut out an ad break](#cut-out-an-ad-break). To choose between speed and exact cuts, see [Fast video copy or Exact frames](#fast-video-copy-or-exact-frames).

#### A few words this guide uses

- **Segment:** a part of the video you are keeping. A video starts as one segment that covers all of it.
- **Playhead:** the line on the filmstrip that marks the frame in the picture.
- **In and out:** where a segment begins and ends.
- **Cut:** a place where two kept segments will be joined.

### Cut out an ad break

1. Move the playhead to where the break starts and press `S` to split the video there.
2. Move to where the break ends and press `S` again. There are now three segments.
3. Click the middle one in the **Segments** list and press `Delete`. The filmstrip hatches out the part that is gone.
4. Move the playhead a little before the cut and press `Space` to check the join.
5. Do the same for other breaks, then click **Export…** and choose **One video**.

If a cut is a few frames off, click the segment and drag its handle, or use the minus and plus buttons beside its in and out. `Ctrl+Z` takes back a mistake.

### Keyboard shortcuts

**Help → Keyboard shortcuts** shows these on one sheet. Single letters and symbols work whenever you aren't typing in a box.

| Keys | What they do |
|---|---|
| `Space` | Play or pause the edit |
| `,` and `.` | Previous and next cut |
| `←` and `→` | Step one frame; with `Shift`, one second |
| `Home` and `End` | Jump to the segment's in and out |
| `I` and `O` | Set in and out at the playhead |
| `[` and `]` | Move the nearest edge one frame earlier or later |
| `S` | Split the segment at the playhead |
| `N` | Start a new segment at the playhead |
| `Delete` | Remove the selected segment; `Backspace` does the same |
| `Ctrl+A` | Select all segments for export |
| `Esc` | Cancel an export, stop playing, or clear the selection |
| `+` and `−` | Zoom in and out |
| `0` | Fit the selection to the timeline; again for the whole video |
| `Ctrl+Z` | Undo a change to the segments |
| `Ctrl+Y` | Redo; `Ctrl+Shift+Z` does the same |
| `Ctrl+N` | New: close the video and start over |
| `Ctrl+O` | Open a video |
| `Ctrl+Shift+O` | Open a project |
| `Ctrl+S` | Save the project |
| `Ctrl+Shift+S` | Save the project under another name |
| `Ctrl+E` | Export |
| `Ctrl+,` | Preferences |
| `F1` | Open this help |
| `Alt` | Reach the menus; the arrow keys move between them |

#### With the mouse

| Mouse | What it does |
|---|---|
| Wheel | Step one frame, over the picture or the filmstrip; with `Shift`, one second |
| `Ctrl+wheel` | Zoom the timeline at the pointer |
| `Shift+click` | On the filmstrip, set the in point there. In the **Segments** list, select a range |
| `Alt+click` | On the filmstrip, end the segment with that frame |
| `Ctrl+click` | In the **Segments** list, add or remove one from the selection |
| Click the picture | Play or pause |

## Questions

### Cutting

#### Does VideoTrimmer change my original video?

No. Export always writes a new file, and VideoTrimmer refuses to save over the video you are trimming.

#### Can I remove several parts at once?

Yes. Keep as many segments as you like and export them in one go. See [Cut out an ad break](#cut-out-an-ad-break).

#### Can I join two different videos, or change the order of segments?

No. All segments come from the one video that is open, and they are always exported in the order they have in it.

#### How do I go back to the whole video?

Click **Reset** above the segment list, or choose **Edit → Keep the whole video**. It is one step, so `Ctrl+Z` brings the segments back.

#### Why did two of my segments become one?

If you drag a segment's edge over its neighbor, the two merge when you let go. `Ctrl+Z` separates them again.

### Exporting

#### Why does my video start a moment before the cut?

**Fast video copy** can only begin at a keyframe, a complete picture that videos store every so often. The file starts at the last one before your cut. Choose **Exact frames** when the cut has to be precise.

#### Will I lose picture quality?

Not with **Fast video copy**, which keeps the original picture as it is. **Exact frames** encodes the picture again; choose **High** quality to stay closest to the original. In both, sound is converted to stereo.

#### Why can't I choose Fast video copy?

There are two reasons. The video is HDR, which has to be converted, or **Size** is set to **Up to 1080p**. For the second, set **Size** back to **Source resolution**.

#### Why is the Export button gray?

The video's format can't be copied into the format you chose; the text above the button says which one. Choose **Exact frames** or another **Format**.

#### Can I save every segment as its own file?

Yes. With two or more segments, **Export…** asks whether you want **One video** or separate files. See [Several segments](#several-segments).

### Your computer and updates

#### Which versions of Windows does it run on?

64-bit Windows 10 and 11.

#### Do I need to install FFmpeg?

No. FFmpeg, the program that reads and writes the video, comes with both the installer and the portable zip.

#### Are my videos sent anywhere?

No. Everything happens on your computer. The app goes online by itself only to ask GitHub whether there is a new version.

#### Is it free?

Yes. VideoTrimmer is free and open source under the MIT License.

#### Do I have to pay attention to updates?

No. VideoTrimmer looks for a new version by itself and puts a dot on the **Help** menu when there is one. See [Updates](#updates).

## Using VideoTrimmer

### Open a video

- Drop a video file on the window.
- Click **Open a video**, or **Open** at the top right, or choose **File → Open video…**.
- In File Explorer, right-click a video and choose **Open with**, then **VideoTrimmer**. The installed version adds itself there.

VideoTrimmer opens MKV, MP4, MOV, AVI, WebM, TS, M2TS and WMV files, and most others FFmpeg can read; choose **All files** in the open window to see those. Long and very large files are fine, because the video is read from the disk as needed.

The top of the window shows the video's name, length, frames per second, number of frames and subtitle tracks. The filmstrip fills in while you work; you don't need to wait for it.

One video is open at a time. Opening another, or choosing **File → New**, closes it. If you have changed segments that aren't saved, VideoTrimmer first asks whether to save them as a [project](#projects).

### The picture and the filmstrip

The picture shows the frame at the playhead. Below it are the play buttons, the position, the **Split** and **New segment** buttons, and the zoom buttons. The filmstrip runs along the bottom. Parts that will be cut out are hatched, and each kept segment has a number.

#### Move around

- Click the hatched parts or another segment on the filmstrip to move the playhead there. Clicking another segment also selects it.
- Click inside the selected segment to move the playhead within it.
- Use the arrow keys or the mouse wheel to step one frame at a time, and hold `Shift` for one second.
- `Home` and `End` go to the first and last frame of the selected segment.

#### Read the position

Times are shown as minutes, seconds and frames, such as `02:15:12`. The position also shows the frame number and **Edit**, which is where the playhead lands in the exported video. It says **(cut)** when the playhead is on a part that won't be kept.

#### Zoom

Zoom in to work frame by frame in a long video: hold `Ctrl` and turn the wheel, use the minus and plus buttons, or press `+` and `−`. **Fit** fills the timeline with the selected segment; click it again to see the whole video.

While you are zoomed in, a bar above the filmstrip shows the whole video. Drag its thumb to move along, or click the bar to jump. Dragging a handle past the edge of the filmstrip also moves the view.

### Segments

The **Segments** list at the right shows every part you are keeping, with its in and out, its length, and where it starts in the export. Click one to select it. The boxes under the list and the handles on the filmstrip change the selected segment.

#### Set where a segment begins and ends

- Drag its handles on the filmstrip.
- Drag the middle of the selected segment to move all of it without changing its length.
- Press `I` or click **In** to begin at the playhead. Press `O` or click **Out** to end there; the frame you see is kept.
- Type a time or a frame number in the boxes and press `Enter`.
- Use the minus and plus buttons beside the boxes to move an edge by one frame. `[` and `]` do it for the edge nearest the playhead.

#### Add, split and remove

- **Split** (`S`) divides the segment under the playhead in two. Nothing is cut out until you remove a piece or drag its handle.
- **New segment** (`N`) keeps another part, from the playhead to the next segment or the end. If the playhead is already in a kept part, it uses the next free space.
- `Delete`, or the **×** on a row, removes a segment. The last one can't be removed.
- **Reset** throws the segments away and keeps the whole video.

#### Undo

**Edit → Undo** and **Edit → Redo** step through changes to the segments: trims, splits, new and removed segments, merges and **Reset**. In a box you are typing in, `Ctrl+Z` undoes the typing instead.

### Play the edit

`Space`, the play button or a click on the picture plays the kept segments one after another with sound, the way the export will join them. If the playhead is on a cut-out part, playing starts at the next kept one.

The buttons beside it, or `,` and `.`, jump to the previous and next cut. While paused they also stop where each segment ends, so you can look at both sides of a cut.

Playback is for checking cuts. It uses a smaller picture than the export, so judge picture quality by the exported file.

### Fast video copy or Exact frames

The **Export** part of the window has two ways to save.

#### Fast video copy

Copies the picture as it is, with no loss of quality, and takes about as long as copying the file. The cut can start slightly earlier than you chose, because a copy has to begin at a keyframe. With several segments, this can happen at each of them.

#### Exact frames

Encodes the parts you keep again, so every cut is on the exact frame. It takes longer. It has more choices:

- **Quality:** **High** is the slowest and keeps the most detail, **Balanced** suits most videos, and **Small** makes the smallest file.
- **Size:** **Source resolution** keeps the size of the picture. **Up to 1080p** makes a larger picture fit 1920 × 1080, which is faster; smaller videos are not enlarged.
- **Subtitles:** draws a subtitle track into the picture. See [Subtitles](#subtitles).

#### Sound

Both ways convert the sound to stereo AAC at 192 kbps, so it plays everywhere. A video's audio tracks are all kept, except when several segments are joined into one video with **Exact frames**: then only the first track is.

### Export

1. Choose **Fast video copy** or **Exact frames**.
2. Choose the **Format**: the same as the source, MP4, MKV or MOV. MP4 plays on the most devices.
3. Click **Export…** or press `Ctrl+E`, and choose where to save.

The strip along the bottom shows the progress. **Cancel** or `Esc` stops the export and deletes the unfinished file. When it is done, a message with the file's name stays until you close it.

#### Several segments

With two or more segments, VideoTrimmer asks how to save them:

- **One video** joins them in order.
- **Separate files** saves each one on its own, with a number after the name you choose: `name_01`, `name_02` and so on.

#### Export only some segments

Select them in the **Segments** list: `Ctrl+click` adds or removes one, `Shift+click` selects a range, and `Ctrl+A` selects all. Selected rows have a check mark and the button says how many it will export. Click a row or press `Esc` to go back to exporting everything.

### HDR videos

HDR10, HLG and Dolby Vision videos are converted to normal color, in the picture you see and in the export, so they don't look gray and washed out on an ordinary screen. This happens by itself. The exported video is no longer HDR.

Because the picture has to be converted, HDR videos are always exported with **Exact frames**.

### Subtitles

#### Draw subtitles into the picture

Choose **Exact frames**. If the video has subtitle tracks, a **Subtitles** row appears; click it to choose a track. Text subtitles and the picture subtitles of Blu-rays and DVDs both work. They then show in every player and can't be turned off. The exported file has no separate subtitle tracks.

VideoTrimmer uses the subtitles inside the video file. It can't add a separate subtitle file.

#### Keep subtitles as separate tracks

Tracks you don't draw in are kept where the format allows it. MP4 and MOV can't hold picture subtitles, so those are left out; MKV can. **Exact frames** leaves out all subtitle tracks when it joins several segments into one video.

### Projects

A project saves your list of segments, so you can close VideoTrimmer and carry on later. It is a small file that remembers where the video is; the video itself is not in it, so keep both.

- **File → Save project** (`Ctrl+S`) saves it. The first time, it asks for a name.
- **File → Save project as…** saves it under another name.
- **File → Open project…**, or dropping the project on the window, opens the video with its segments.

A dot after the name at the top of the window means there are changes you haven't saved. The export choices are not part of a project.

If you moved or renamed the video, open it first and then open the project. The segments go onto the open video, and saving the project remembers the new place.

### Preferences and windows

Open **Edit → Preferences…**, press `Ctrl+,` or click the gear at the top right. Choose a light or dark **Theme** and one of seven colors under **Tint color**. Changes show at once; **OK** keeps them and **Cancel** puts the old look back.

The main window, Preferences and this help window reopen where you left them, with the same size. The shortcuts sheet remembers its position. If a monitor is gone, they move to one that is there.

### Updates

VideoTrimmer looks for a new version on GitHub shortly after it starts and every six hours while it is open. If there is one, a message says so, **Help** gets a dot, and the last part of its menu offers the update.

- **Help → Check for Updates…** looks right away and tells you the answer.
- **Download and install** downloads the new version while you keep working. VideoTrimmer then asks before it closes to install it. Windows asks for permission, and VideoTrimmer opens again with the same video.
- **Later** puts it off. A version that is already downloaded waits in the **Help** menu until you close VideoTrimmer.

Save your segments as a project before you install, because segments you haven't saved are not kept.

The update always goes to the installed version, even if you started a portable copy. To update a portable copy, download the new zip from the [releases page](https://github.com/dgoldwas/VideoTrimmer/releases).

**Help → What's new** shows the changes in each version, and **Help → About VideoTrimmer** shows the version you have.

### Install and remove

- **Installer:** run `VideoTrimmer-<version>-Setup.exe` from the [releases page](https://github.com/dgoldwas/VideoTrimmer/releases). If your computer doesn't have the Microsoft .NET 8 Desktop Runtime, Setup downloads it from Microsoft first. VideoTrimmer is then in the **WarmButter** folder of the Start menu.
- **Portable zip:** unpack `VideoTrimmer-<version>-win-x64.zip` anywhere and run `VideoTrimmer.exe`. It needs nothing installed.

To remove the installed version, use **Installed apps** in Windows Settings. Your videos and projects are not touched.

## If something goes wrong

### Problems and fixes

#### A video doesn't open

If the message says **Could not read video**, the file is damaged, isn't a video, or is a kind FFmpeg can't read. Check that it plays in another player, and copy it to your own drive if it is on a network or a phone.

#### "FFmpeg not found" at the bottom of the window

A part of VideoTrimmer is missing. Run the installer again. If you use the portable zip, unpack all of it, including the `tools` folder.

#### An export failed

The message says why. These help most often:

- If you changed the **Format**, choose **Exact frames**, or set the format back to **Same as source**.
- Make sure the drive has enough free space and that you may save in that folder.
- Close other programs that have the file open.

#### "This Dolby Vision video needs libplacebo and a working Vulkan driver"

Some Dolby Vision videos can only be converted with the graphics card. Install the latest driver for it from its maker.

#### A project says its video was not found

The video was moved, renamed or deleted, or its drive isn't connected. Open the video from its new place first, then open the project again.

#### The update check fails

Check the internet connection. GitHub also limits how often a computer can ask; if the message says so, try again in an hour. You can always download the latest version from the [releases page](https://github.com/dgoldwas/VideoTrimmer/releases).

### Report a problem

Choose **Help → Report a problem…**. Your browser opens a new report on GitHub with your VideoTrimmer version, Windows version and processor type filled in. Nothing is sent until you submit it there, and you need a free GitHub account.

Say what you did, what you expected and what happened instead. If a message appeared, copy its words. Reports on GitHub are public, so leave out anything private.
