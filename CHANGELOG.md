# Change Log

## 1.0.0 · 2026-12-17

- Add a root Uninstall.exe that checks the installation path and related MSI product before opening Windows uninstall confirmation.
- Group the runtime under App, keep English and Simplified Chinese satellite resources, and retain native XAML lookup paths.
- Count actual exported Office pages, isolate temporary documents and roll back partially published outputs.
- Protect newer and damaged settings, limit request waits and defer shell registration until MSI commit.
- Compare unsigned and returned payloads and allow checked recovery of interrupted draft uploads.
- Display version 1.0.0 in the app and installer. Internal upgrade version 1.3.0 preserves ordering.

## 1.2.9 · 2026-12-17

- Disable Windows Installer Restart Manager integration for installs, upgrades, repairs, removals and scope changes. Suppress automatic reboots and keep the restart prompt when files are in use.

## 1.2.8 · 2026-12-17

- Check Windows Installer availability, wait with cancellation and retry error 1618 for up to five minutes. Explain common failures in Chinese and English.
- Offer launch or repair for the same installed version and edition.
- Check the registered Explorer package and its external path independently of the desktop process. Shorten the compact menu description.

## 1.2.7 · 2026-12-16

- Keep the WinUI process independent of the Explorer extension's sparse package identity. This prevents the app from exiting when Explorer activates the registered menu server.
- Add a registered COM activation regression test and exercise both the Lite launcher and the Explorer menu in focus tests.

## 1.2.6 · 2026-12-16

- Draw installer buttons without inactive default outlines and balance tray menu padding at fractional DPI.
- Update only the compact flag and menu header on toggles. Delegate standard backdrop activation to WinUI and record versioned XAML and CLR errors.
- Exercise Explorer focus loss and both shell menu implementations after repeated toggles.

## 1.2.5 · 2026-12-16

- Move cancellation buttons closer to the expander, extend drops across the conversion viewport and show a borderless, theme-aware Mica tray menu.
- Publish compact Explorer settings independently using atomic snapshots.
- Allow interactive setup cancellation during extraction and before MSI commit, with rollback for shell registration on fresh installs.

## 1.2.4 · 2026-12-16

- Keep complete WinRT metadata in both editions, guard preset and settings events, and align cancellation buttons.
- Add a compact themed tray menu and put preset configuration before More in compact Explorer menus.
- Use the File Converter name on shortcuts and menus. Add a desktop shortcut and report installation progress from file operations and MSI stages.

## 1.2.3 · 2026-12-16

- Render the application logo from SVG in WinUI and setup. Generate system icon sizes from the same artwork and request a DPI-matched tray icon.

## 1.2.2 · 2026-12-16

- Clear the setup option background on every repaint to prevent overlapping labels, stale selection marks and black rectangles. Use a circular keyboard focus indicator.

## 1.2.1 · 2026-12-16

- Replace previous installations automatically, simplify folder choices and follow Windows app theme, accent and UI language.

## 1.2.0 · 2026-12-16

- Stack setup choices vertically and show the folder picker only for custom installations.

## 0.1.10 · 2026-12-16

- Choose current-user or all-users installation, edit the destination or browse for a local folder, and reuse registered paths during upgrades.

## 0.1.9 · 2026-12-16

- Add a bilingual setup window for Lite and Full, with progress, completion and error states.
- Run Windows Installer silently and launch compression and Explorer registration helpers without allocating a console.

## 0.1.8 · 2026-12-16

- Offer Lite and Full x64 installers with in-place edition switching.
- Prompt for the official .NET 10 x64 Runtime download when the Lite apphost cannot start, including Explorer requests.
- Trim the private runtime and WinUI projections, and apply optional Windows compression to selected installed binaries.

## 0.1.7 · 2026-12-16

- Keep the tray icon throughout the application lifetime and simplify the progress close prompt.
- Clarify the close delay and add an optional compact Explorer menu with twelve presets and a More command for importing files.
- Ship a single x64 EXE installer with automatic Windows Installer logs.

## 0.1.6 · 2026-12-16

- Remove the unread FFmpeg progress pipe and cancel active encoders independently of log output.
- Pass cancellation through multi-stage conversions, limit PDF raster batches and reduce queue and progress refresh work.
- Package the WinUI SDK subset and increase MSI compression.

## 0.1.5 · 2026-12-16

- Restore the full flat Windows 11 Explorer preset list and original classic menu grouping.

## 0.1.4 · 2026-12-16

- Decouple optional Explorer registration from application startup and include the x64 CRT required by Ghostscript.

## 0.1.3 · 2026-12-16

- Replace the separate preset chooser with cascading menus of up to ten rows.

## 0.1.2 · 2026-12-16

- Limit Explorer menus to ten rows with native classic scrolling and a scrollable preset chooser on Windows 11.

## 0.1.1 · 2026-12-16

- Apply the app accent to controls, use monochrome interface icons and move pane navigation to the title bar.
- Add output folders and local history for completed conversions.
- Simplify the About dialog and align settings fields.

## 0.1.0 · 2026-12-16

- Start the independent WinUI 3 x64 release series.
- Add Chinese and English UI, light and dark modes, backdrop choices and an accent color picker.
- Commit numeric preferences on focus loss and align preset ordering actions to the right.

# Upstream history · Tichau/FileConverter

## Version 2.2

- New: AMD AMF hardware acceleration option for MP4/MKV H.264 conversions (thanks to bharatvansh).
- New: Support new image input and output format: avif (github issue #619) (thanks to Techpotato1).
- New: Indonesian translation (thanks to itsmefdil).
- New: Urdu translation (thanks to hamzaharoon1314).
- New: Hungarian translation (thanks to Zyvrec7 and stohlferenc).
- New: Polish translation (thanks to Maerek and MrPrince419).
- New: Swedish translation (thanks to rkalitta).
- Fixes: Issue where progress bar was not updated with ffmpeg conversions (issue #525, #603, #589, #680).
- Fixes: Issue where wrong preset may be used when trying to convert more than 16 files (issue #614 and #567) (thanks to  cypress-exe)
- Fixes: Various English grammar corrections and improvements (thanks to One-Hoopy-Frood).
- Fixes: Traditional Chinese translation issues (thanks to NeKoOuO).
- Fixes: Vietnamese translation issues (thanks to thaovd).
- Tech: Update ffmpeg to v8.0.1 and ImageMagick to v14.10.
- Tech: Remove deprecated dependency (Office). Replace it with NetOffice.

## Version 2.1

- New: Option to use NVidia hardware acceleration for mp4 video (thanks to tacheometry).
- New: Add Gif to Image conversion support (issue #433, #115) (thanks to RTnhN)
- New: Persian translation (thanks to MrHero118 and Mehrdad32).
- New: Serbian translation (thanks to crnobog69).
- New: Japanese translation (thanks to oogamiyuta).
- New: Czech translation (thanks to AidyTheWeird).
- New: Korean translation (thanks to Alanimdeo).
- New: Vietnamese translation (thanks to vrykolakas166).
- New: Russian translation (thanks to iliamak).
- Fixes: Issue where video where rotated when using the To Mp4 scale 25% and 75% presets.
- Fixes: Hebrew translation issues (thanks to AshiVered).
- Fixes: Traditional Chinese translation issues (thanks to NeKoOuO and PeterDaveHello).
- Tech: Update ffmpeg to v7.1 and ImageMagick to v14.4 (issue #527).
- Tech: Update project installer to Wix 5.
- Tech: Migrate packages.config to PackageReferences.

## Version 2.0.2

- New: Hebrew translation (thanks to AshiVered).
- Fixes: Issue where installer was not working due to registry key not updated correctly during install (issue #382).
- Fixes: Update chinese translations (thanks to jie65535).
- Fixes: Issue where tempo/pitch conversion settings were not considered as default settings resulting is some issues during backward compatibility check.

## Version 2.0.1

- New: Tempo and pitch conversion presets in default settings (github issue #18).
- New: Russian translation (thanks to dragomano).
- Fixes: Issue where File Converter was not appearing in Windows explorer after a successful install (issue #389).
- Fixes: Issue where newly supported input types (ts, heic, ...) were not used in presets (github issue #388).
- Fixes: Issue where standard output was not activated when started from command line.

## Version 2.0

- New: Possibility to create custom command line preset for types converted with FFMPEG (video and audio) (github issue #19 #18 #41 #61 #73 #128 #140 #153 #177 #182 #225 #255 #310 #314 #316 #325).
- New: Possibility to create preset folders in File Converter context menu.
- New: Ability to drag and drop to move conversion presets.
- New: Possibility to export and import conversion presets to share it with other users.
- New: More presets for scale and rotation in File Converter default configuration.
- New: Display conversion progress on the Windows taskbar item.
- New: Display estimated remaining time for each jobs.
- New: Support new image input formats: arw, cr2, dds, dng, jfif, nef, raf, tif and heic (github issue #29 #96 #113 #130).
- New: Support new video input formats: 3gpp, mpg, rm, ts (github issue #23 #59 #101 #318).
- New: Support new audio input formats: m4b, opus (github issue #111 #351).
- New: Icons on context menu elements and conversion preset list actions.
- New: Remove the need to ask administrator privileges to edit File Converter settings (github issue #4 #30 #32).
- New: Highlight in red elements that contains errors in the preset list.
- New: Messages logged from main thread are now displayed in the console standard output.
- New: Add the bookmarks in pdf when converting from word file (thanks to wangweirui).
- New: Possibility to use conversion date in output file path template (github issue #56).
- New: Option to copy files in clipboard after conversion (thanks to hsayed21).
- New: Brazilian Portuguese translation (thanks to Marhc).
- New: Spanish translation (thanks to Chachak).
- New: Italian translation (thanks to Davide).
- New: German translation (thanks to nikotschierske).
- New: Simplified Chinese translation (thanks to Snoopy1866).
- New: Turkish translation (thanks to MayaC0re).
- New: Hindi translation (thanks to vishveshjain).
- New: Arabic translation (thanks to Mahmoud0Sultan).
- New: Traditional Chinese translation (thanks to Sedimentary-Rock).
- New: Greek translation (thanks to CrisBalGreece).
- Change: Portuguese translation improvement (thanks to hugok79).
- Change: Rework extension so it uses the settings file on disk instead of registry settings (github issue #22 #32 #176 #340 #343).
- Change: Some UX improvements.
- Change: Replace Pledgie donation button by Paypal donation button since Pledgie does not exist anymore.
- Change: Correction of spell mistakes in the french translation (thanks to Sylvain Pollet-Villard).
- Change: Change output files timestamp to match original file (github issue #33) (thanks to Diego López Bugna).
- Fixes: Issue where there was a maximum number of files to convert at the same time depending on the length of file paths (github issue #86).
- Fixes: Issue where File Converter version upgrade download was not working due to an issue with https encryption.
- Fixes: Issue where output video was not working correclty on some video players like Quick time (github issue #34) (thanks to Diego López Bugna).
- Fixes: Issue where icons and images were blurry on high dpi device.
- Fixes: Issue where file with 'Error' in there name were generating false negative result (github issue #247).
- Tech: Complete rework of the project architecture to be able to improve it in a long term perspective. The project is now using the MVVM Community Toolkit and is following more closely this design pattern.
- Tech: Update ffmpeg to v6.1.1 and ImageMagick to v13.5.
- Tech: Update SharpShell to v2.7.2.
- Tech: Change ghostscript version from 9.21 to 10.02.1.
- Tech: Update project to Visual Studio 2022 and installer Wix 4.
- Tech: Update project to .NET framework 4.8.
- Tech: Check for .NET framework version in installer and prompt the user if the required version is not installed.
- Tech: Remove sharpshell tools from installer dependencies. The shell extension is now registered by File Converter application (github issue #39 #46).
- Tech: Remove Windows Vista support and 32bit platform support. Use File Converter 1.2.3 if you need these.

-------------------------------------------------------------------------------------------------------------

## Version 1.2.3

- Fixes: Issue where the scale was not working for image conversions depending on the application current language.
- Tech: Include office library dependencies in package config (now you don't need to install office to build the project).
- Tech: Upgrade Ghostscript to version 9.21.
- Tech: Update ImageMagick to version 7.0.5.

## Version 1.2.2

- New: Portuguese translation (thanks to Khidreal).
- Fixes: Issue where scale was corrupted when switching application language (github issue #5).
- Fixes: Issue where file metadata were not copied when converting to aac format (github issue #15).
- Tech: Update to ffmpeg 3.2.2 version.
- Tech: Improve security using https instead of http for upgrade system and links (thanks to TheAresjej).

## Version 1.2.1

- Fixes: Issue where audio file tags were not copied in a format readable by Windows.
- Fixes: Issue where the default language was set to french (github issue #6).
- Fixes: Issue where the size of a pdf generated from images was not consistent.
- Change: Small improvements of File Converter application and installer interface thanks to TheAresjej (github issues #7 and #8).

## Version 1.2

- New: Possibility to convert Word documents (docx, odt and doc) to pdf and images (this feature is only available if you have Microsoft Word installed).
- New: Possibility to convert Excel documents (xlsx, ods and xls) to pdf and images (this feature is only available if you have Microsoft Excel installed).
- New: Possibility to convert PowerPoint documents (pptx, odp and ppt) to pdf and images (this feature is only available if you have Microsoft PowerPoint installed).
- New: Possibility to convert images and documents to webp format.
- New: Support new image input format: webp.
- New: Add the possibility to cancel image, CDA extraction and gif conversions.
- Fixes: Issue where multiple conversion jobs were created for the same file resulting in an error message.
- Tech: Improve application performances on startup.
- Tech: Improve diagnostics.

## Version 1.1

- New: Localization system. File Converter can now be translated in multiple languages. The default language is the same than your OS language (if available).
- New: Add the possibility to choose the application language in the application settings.
- New: Add french localization.
- New: Possibility to convert a Pdf file into image files (one image per page).
- New: Possibility to convert an image into a Pdf file.
- New: Possibility to encode videos using theora video codec and Ogg vorbis audio codec in a ogv container.
- New: Possibility to change the number of channels of an audio file (stereo -> mono, 5.1 -> stereo, ...).
- New: Improve the application upgrade UI. If you quit the application during the upgrade downloading, you will now see the download progress.
- New: File converter is now available for Windows 32 bits systems (download the x86 installer).
- New: Add an application option to choose the maximum number of simultaneous conversions.
- Change: Improve the application help start page (when you launch File Converter directly from the executable) with an animated picture.
- Change: Improve the output type dropdown visualization (splitting it by categories).
- Fixes: Issue where it was impossible to rotate an image for the output types: jpg and png.

## Version 1.0

- New: File Converter is now certified by Microsoft Authenticode.
- New: Add an about section that contains information on the software development (change log, documentation link, report issue link).
- New: Split conversion preset settings and application settings to improve ergonomic design.
- New: Add help shortcuts in the conversion preset edition interface that links directly to the corresponding documentation page.
- New: Add shortcuts in start menu.
- New: Create a donation campaign on Pledgie and linked it in the about section.
- Fixes: Issue with Avast antivirus where File Converter and Windows explorer was frozen when the user tried to use File Converter.
- Fixes: Issue where it was impossible to convert files from a network path.

## Version 0.7

- New: Possibility to encode videos using VP9 video codec and Ogg vorbis audio codec in a webm container.
- New: Possibility to convert videos and images to gif.
- New: Possibility to convert gif files to videos.
- New: Possibility to remove audio from video files (mkv, mp4, avi and webm output file formats).
- New: Add feedback to indicate that the application will automatically terminate (after conversions) (github issue #1).
- New: Support new video input formats: ogv and mpeg.
- New: Support new audio input format: oga.
- New: Possibility to cancel some conversion jobs (gif/cda and image conversion jobs are not cancelable for now).
- Fixes: Issue where video can't be compressed using H.264 codec (mp4 or mkv presets) when its size (width or height) is not divisible by 2 (append a lot when the user tries to scale a video) (github issue #2).
- Fixes: Issue where "Clamp to power of 2 size" option didn't work well with images that already have a power of 2 size.
- Fixes: Issue where conversion progress was not updated correctly (for converters based on ffmpeg).
- Fixes: Issue where converting a video into the ogg format did not extract audio in an ogg file correctly.
- Fixes: Issue where simultaneous read on the same CD drive was performed when files from different conversions came from the same drive (other than cda extraction preset).
- Fixes: Issue where the path generator was unable to create a valid path if the input file was at the root of a drive.
- Tech: Annotate the conversion presets to know if there are default preset or user preset in order to improve the upgrade process.

## Version 0.6

- New: Possibility to encode videos using H.264 video codec and AAC audio codec in a mp4 container (more portable than mkv).
- New: Support new image input file formats: psd, tga, svg and exr.
- New: Support new video input file format: m4v.
- New: Possibility to rotate images and videos.
- New: Remove restriction on image size to convert to ico file format (it is now possible to convert all images to ico).
- New: Add "Clamp to power of 2 size" option in image conversion.
- New: Support input images encoded in 16 bits or 32 bits per color channel.
- Fixes: Issue where the installer detects the uses of the extension dll in explorer, ask the user to restart it and fail to do it.
- Fixes: Issue where it is impossible to delete a conversion preset defined in default settings.
- Fixes: Issue where the Windows context menu does not contain user preset after an application upgrade.
- Fixes: Issue where some registry keys remain after file converter uninstall.
- Fixes: Issue where aac bitrate was not saved.
- Fixes: Issue where settings serialization version was not updated.
- Change: Allow the user to scale images until 1600% size (useful to scale pixel art images).

## Version 0.5

- New: Software update system. The application now checks if a new version of File Converter is available.
- New: Possibility to scale images and videos.
- New: Possibility to encode videos (avi output file format) using Xvid video codec and Mp3 audio codec.
- New: Support new video input file formats: 3gp, webm and wmv.
- New: Add a help window to explain how file converter works when you launch it without using the context menu.
- Fixes: Problem to convert images when accentuated characters were present in their path.
- Tech: Update ffmpeg version (aac encoding is not anymore experimental).

## Version 0.4

- New: Possibility to encode videos (mkv output file format) using H.264 video codec and AAC audio codec.
- New: Possibility to extract Audio CD content.
- New: Possibility to encode audio in aac format.
- New: Possibility to encode images (png, jpg and ico formats).
- New: Support new audio input file format: aac
- New: Support new video input file formats: bik, flv, mov, mkv
- New: Support new image input file formats: bmp, tiff, png, jpg and ico.
- New: Multi-thread conversion (file converter will now start multiple conversions at the time depending on your number of cores).
- New: Copy the currently selected preset when clicking on the add preset button.
- New: Add "My Documents", "My Music", "My Videos" and "My Pictures" folder to output file name generator.
- New: Possibility to choose if the application quit after succeeded conversions.
- Fixes: Reordering presets does not update the registry.
- Fixes: Merge default settings with user settings to prevent errors when upgrading the application.
- Tech: Handle incorrect user settings case.
- Tech: Improve diagnostics system (compatibility with logs from multiple threads, dump files in AppData folder and error messages).
- Tech: Update ffmpeg version.

## Version 0.3

- New: Possibility to extract audio from videos.
- New: Support new input file formats: aiff, m4a, avi, mp4.
- New: Quality settings for Mp3 (Encoding mode vbr/cbr and bitrate).
- New: Quality settings for Ogg (Bitrate).
- New: Quality settings for Wav (bits per sample: 8, 16, 24 or 32).
- New: Add output file path template system.
- New: Add button to move up or down a preset.
- New: Add input files post conversion action (No action, move in archive folder or delete).
- New: Add categories on input file extensions.
- Fixes: Lose focus of main window don't terminate the application.
- Fixes: The application icon now have a correct resolution at any size.
- Tech: Add error codes on error messages.

## Version 0.2

- New: Support new input file format: ape.
- New: Add notion of conversion preset (in order to customize the conversion possibilities).
- New: Add settings window to edit conversion presets.
- New: Add application icon.
- New: Customize application installer.
- New: Add diagnostic window to read the application logs.

## Version 0.1

- New: Add decode support for file formats Mp3, Ogg, Wav, Flac, Wma
- New: Add encode support for file formats Mp3, Ogg, Wav, Flac
- New: UI to visualize the conversion progress
