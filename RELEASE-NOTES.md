# Ocular Orifice 1.5.4

Fixes video format selection and makes unexpectedly low resolution visible before single-video downloads.

- Use yt-dlp maintained default YouTube clients instead of forcing mweb.
- Include higher-quality combined video/audio formats in selection.
- Prioritize resolution in Best mode.
- Ask before accepting unexpectedly low-resolution single videos.
- Pin checked format IDs and verify both output dimensions.
- Serialize daily component updates with downloads.
- Build and test on Windows; distribute an Inno Setup installer through the existing in-app updater.

After updating, click Update components, choose Best, and retry the video. When offered, replace the existing low-quality file.

MP4 Editing is a codec preference, not a guarantee of H.264 conversion. Per-item low-quality confirmation and final-dimension checks do not yet apply to playlists. Live downloads depend on YouTube and are not covered by the offline CI tests.
