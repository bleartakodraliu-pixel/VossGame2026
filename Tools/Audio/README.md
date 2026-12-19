# Voss audio tools

The game's music, ambience, sound effects and Voss's voice are rendered offline by the scripts in this folder into
`Assets/Resources/Audio`. Nothing is downloaded or streamed at run time.

| Folder in `Assets/Resources/Audio` | Made by | Used by |
|---|---|---|
| `Music/<MusicId>.ogg` | `generate_soundscape.py` | `AudioManager.PlayMusic` |
| `Sfx/<SfxId>/*.ogg` (one or more variants) | `generate_soundscape.py` | `AudioManager.Play / PlayAt / GetClip` (a random variant, never the same twice in a row) |
| `Voice/vo_<hash>.ogg` | `generate_voice.py` | `GameManager.VossSays`, through `VoiceOver.Find(text)` |

Import settings (streamed music, mono voice, decompressed one-shots) are applied automatically by
`Assets/Editor/VossAudioImport.cs`.

## Setup (once)

```sh
python3 -m venv ~/.venvs/voss-audio
~/.venvs/voss-audio/bin/pip install -r Tools/Audio/requirements.txt
# Kokoro TTS model (Apache-2.0), about 350 MB:
curl -L -o ~/.venvs/kokoro-v1.0.onnx https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/kokoro-v1.0.onnx
curl -L -o ~/.venvs/voices-v1.0.bin  https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/voices-v1.0.bin
```

## Voss's voice

Every line Voss says is listed in `voice_script.json`. **`text` must be exactly the subtitle shown in the game**: the
clip's file name is a hash of that text, so the game only ever plays a recording of the very words on screen. If you
change a line in the code, change it here too and regenerate; until then the game shows the subtitle with the old
placeholder cue and logs a warning in the editor, and the regression test `every Voss line has a recording` fails.

```sh
~/.venvs/voss-audio/bin/python Tools/Audio/generate_voice.py --model ~/.venvs/kokoro-v1.0.onnx --voices ~/.venvs/voices-v1.0.bin
~/.venvs/voss-audio/bin/python Tools/Audio/verify_voice.py      # Whisper transcribes every clip and compares it word for word
```

- `voice` / `speed` / `sentence_pause` at the top of the script set the delivery (voice `am_michael`, speed 0.9).
  Other male voices to audition: `am_fenrir`, `am_puck`, `bm_george`, `bm_fable` (`--voice bm_george`), or a blend
  such as `--voice am_michael:0.7+bm_george:0.3`.
- `speak` changes pronunciation only (e.g. `REASON` is written in capitals but spoken as a word); the generator refuses
  a `speak` that says different words.
- `fx`: `radio` = the laboratory's speakers (band-limited, lightly compressed, faint hiss and crackle, a hard room);
  `tape` = the reel-to-reel recorder (wow and flutter, tape hiss). The voice is played from the tape recorder itself,
  in 3D.
- The subtitle appears in the same frame as the first word and stays until 0.3 s after the last
  (`SubtitleController`); the music and room tone duck while Voss speaks.

## Music and soundscape

```sh
~/.venvs/voss-audio/bin/python Tools/Audio/generate_soundscape.py               # everything, ~1 minute
~/.venvs/voss-audio/bin/python Tools/Audio/generate_soundscape.py --only Menu Drip --wav /tmp/listen
```

All of it is synthesised (strings, felt piano, music box, bowed glass and steel, convolution reverb) and every loop is
rendered on a circular timeline, so it loops without a seam. The cues share one motif: the slow D-minor waltz the music
box plays in the menu, heard again far away in the theatre, bent out of tune in the final experiment and on the piano at
the end.

| Cue | Where |
|---|---|
| `Menu` | main menu: the motif on an old music box over slow strings |
| `Drone` | the theatre: a held D in the cellos, lost piano notes, wind, far-off glass |
| `Laboratory` | the laboratory: bowed steel a tritone apart, a pulse that comes and goes |
| `Tension` | the final experiment: a semitone ostinato, heartbeat, rising clusters |
| `Resolve` | "EXPERIMENT COMPLETE" (the fake ending; the game cuts it off) |
| `Ending` | the truth and the victory screen: the motif on piano, strings |

Ambience: `RoomTone` (the theatre's air and wind), `LabTone` (ventilation, mains hum), `MachineHum` (the specimen
tank), `Static` (electrical buzz), `TapeHiss`; one-shots with several variants each: `Drip`, `Creak`, `Knock`,
`DistantSteps`, `Whisper`, `PipeGroan`, `WindGust`, `MusicBox`, `Debris`, plus `Applause`, `Projector`, `PowerDown`,
`DoorSlam`, `TapeButton`. Which one-shots each area plays is set in the scene builders (`AmbientSoundscape.Configure`).
