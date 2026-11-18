# The opening cinematic's tools

Cutscene 01 of Episode 0, The Last Garden, as data. Two files describe the cinematic, and two programs read them: a preview renderer, and a bake that writes C# for the Unity player.

| File | What it is |
| --- | --- |
| `cine01.py` | The cinematic: materials, the eight blockout sets of the screenplay, its shots, movement, subtitles, notes, cards and fades, and the list of cuts |
| `prologue.py` | The animated prologue, "A Brief History of Terrible Decisions": a ninth set of flat shapes on a parchment wall, and the 38 shots that open the timeline |
| `cinelib.py` | The data model. Everything is a function of time, so any frame can be drawn alone |
| `render.py` | A small flat-shaded renderer that draws what the Unity player shows |
| `bake.py` | Writes `EwCine01Data.cs`, `EwCine01Build.cs` and `shotlist.md` |
| `check_player.py` | A Python copy of `EwCinePlayer`'s playback code, compared with the reference frame by frame, in every cut |
| `check_room.py` | Checks that the black room the player watches from never shows in the live camera's picture, in any shot |
| `shotlist.md` | The shot list to read. Generated |

```
python3 cine01.py                       # print the cuts and the timed shot list
python3 render.py sheet sheet.png       # contact sheets: two frames per shot
python3 render.py sheet s.png P,J       # only the shots whose names start with P or J
python3 render.py frame 123.4 f.png     # one frame, at a time on the timeline
python3 render.py seq A,B out           # one mp4 per sequence letter
python3 render.py concat out all.mp4    # join every sequence: the whole timeline
python3 render.py concat out c0.mp4 0   # join only the sequences that cut 0 plays
python3 bake.py                         # carry the cinematic to Unity
python3 check_player.py                 # check the player's logic
python3 check_room.py                   # check that the black room stays out of the picture
```

## One timeline, several cuts

All 128 shots sit on one timeline, 9 minutes 31 seconds long. A cut is a list of the parts of that timeline to play, so the same shots serve every version:

| Cut | What it plays | Length |
| --- | --- | --- |
| 0 | The prologue, then the battle: sequences P and F to L | 5:50 |
| 1 | The prologue, then the whole original: everything | 9:31 |
| 2 | The original alone: sequences A to L without the three bridge shots | 7:23 |
| 3 | The original's short cut: cut 2 without the shots marked extended | 4:54 |

The cuts are defined at the end of `cine01.py`. Shots F1a, F1b and F1c are the bridge: the three battlefield beats that the prologue's last page asks for. They play only in the cuts that hold the prologue, and everything they use is hidden outside them.

## The prologue's flat pictures

The prologue stands in for hand-drawn animation with cut-out shapes on one long wall, filmed head-on. Each of the script's eight pages has its own stretch of wall, 60 m from the next, with small insert pictures above and below it.

- `Ink` in `prologue.py` draws the shapes. Each new shape sits 8 mm nearer the camera than the last, so later shapes cover earlier ones. Unity's depth buffer sorts them the same way.
- Words that stand in the picture, such as a sign or a stamp, are made with `label()`. Unity draws 3D text over everything else, and so does the preview. Nothing can cover words, so a wipe that passes over a sign has to put the sign out as it passes.
- Each page starts at the time the script gives it, and the narrator speaks at 2.9 words a second, the pace that fits those times.

The preview and Unity agree on where things are and when they move. They differ in lighting, because Unity lights the three-dimensional sets with the scene's own sun; in what hides what in those sets, because the preview draws far things first and Unity uses a depth buffer; and in the lettering, because Unity uses its built-in font.

Needs Python 3 with numpy and Pillow, and ffmpeg for video.
