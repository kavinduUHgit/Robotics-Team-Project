# Voice command check (Whisper → IntentParser)

- Date: 2026-12-14. Audio: 20 commands spoken by macOS `say` (default voice), 16 kHz mono 16-bit, the
  format `MicrophoneCapture` produces.
- Pipeline: the project's `WhisperSpeechToText` (Whisper-tiny, CPU backend, run from Edit mode because the
  editor couldn't stay in front for Play mode), then the same `IntentParser` and threshold (0.6) that the
  voice controller uses. The router step after the parser is shared with the console and was checked end to
  end in Phase 4 (the "go home" recording docked the robot).
- Per-phrase data: `voice_check.csv`.

| Metric | Result |
|---|---|
| Commands understood correctly | **18 / 20 (90 %)** |
| Transcription time per command | 0.6–1.1 s (CPU, editor in the background) |
| Unsafe misreads | 1 before the fix, 0 after |

## Misses
- **"end focus" → Whisper heard "and focus."** Because "and" is a filler word, this parsed as *start* a
  25-minute focus: the opposite of what was asked. **Fixed:** the normaliser now reads a leading
  "and focus" as "end focus", and "and focus." is in the labelled phrase set (EditMode test). It now parses as
  EndFocus.
- **"go to sleep" → Whisper heard "Coaches League".** This is a synthetic-voice mishearing. The parser rejected
  it (Unknown, confidence 0.00), so the robot did nothing and asked to repeat: the safe failure.

With the fix, 19 / 20 of these recordings give the right command. Synthetic speech is clearer than a real
voice in a real room, so treat this as an upper bound; a real-microphone check by hand is listed in the README.
