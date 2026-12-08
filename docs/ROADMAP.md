# Follow-up work

| Priority | Work | Why | Rough effort |
| --- | --- | --- | --- |
| 1 | Verify on a clean Windows 10 and Windows 11 VM, including low disk space, access-denied folders, Explorer and abrupt shutdown. | Desktop tests on one development machine cannot cover shell policy, storage drivers or permission differences. | 1–2 days |
| 2 | Expand the codec and playback test set to include variable frame rate, damaged duration metadata, subtitles and multiple audio tracks. | The current routes select the first applicable streams. Successful muxing alone cannot establish compatibility with every player. | 2–3 days |
| 3 | Profile cold WPF startup on representative machines. | Warm development-machine startup still exceeds the original 300 ms goal. | 1–2 days |
| 4 | Evaluate fair scheduling under sustained load. | Two crash-releasing encoder slots bound concurrency, but waiting jobs currently compete for the next free slot without FIFO ordering. | 1 day |
