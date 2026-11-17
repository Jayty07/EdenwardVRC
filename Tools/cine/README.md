# The opening cinematic's tools

Cutscene 01 of Episode 0, The Last Garden, as data. One file describes the cinematic, and two programs read it: a preview renderer, and a bake that writes C# for the Unity player.

| File | What it is |
| --- | --- |
| `cine01.py` | The cinematic: materials, eight blockout sets, 87 shots, movement, subtitles, notes, cards and fades |
| `cinelib.py` | The data model. Everything is a function of time, so any frame can be drawn alone |
| `render.py` | A small flat-shaded renderer that draws what the Unity player shows |
| `bake.py` | Writes `EwCine01Data.cs`, `EwCine01Build.cs` and `shotlist.md` |
| `check_player.py` | A Python copy of `EwCinePlayer`'s playback code, compared with the reference frame by frame |
| `shotlist.md` | The shot list to read. Generated |

```
python3 cine01.py                       # print the timed shot list
python3 render.py sheet sheet.png       # contact sheets: two frames per shot
python3 render.py sheet s.png G,J       # only the shots whose names start with G or J
python3 render.py frame 123.4 f.png     # one frame
python3 render.py seq A,B out           # one mp4 per sequence letter
python3 render.py concat out all.mp4    # join them
python3 bake.py                         # carry the cinematic to Unity
python3 check_player.py                 # check the player's logic
```

The preview and Unity agree on where things are and when they move. They differ in lighting, because Unity lights the blockout with the scene's own sun, and in what hides what, because the preview draws far things first and Unity uses a depth buffer.

Needs Python 3 with numpy and Pillow, and ffmpeg for video.
