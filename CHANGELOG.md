# Changelog

## 0.1.1

- Fixed audio-only WebM conversion to video containers. Container changes try a stream copy and retry with an encoder when the muxer rejects the streams.
- Added media-time progress, estimated time remaining and duration-based timeouts. FFmpeg jobs run below normal priority with two concurrent slots per user.
- Active jobs survive focus changes and additional launches. Hide a job in a draggable progress pill and confirm cancellation with a second click or Esc.
- Success offers Open and Show in folder. Failures retain diagnostic details and offer Documents/Converted when the source directory denies output creation.
- Install the new setup over 0.1.0 to upgrade in place.
