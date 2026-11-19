# The opening cinematic's tools

Cutscene 01 of Episode 0, The Last Garden, as data. Two files describe the cinematic, and two programs read them: a preview renderer, and a bake that writes C# for the Unity player.

| File | What it is |
| --- | --- |
| `cine01.py` | The cinematic: materials, the eight blockout sets of the screenplay, its shots, movement, subtitles, notes, cards and fades, and the list of cuts |
| `prologue.py` | The animated prologue, "A Brief History of Terrible Decisions": a set of flat shapes on a parchment wall, and the 38 shots that open the timeline |
| `prologue_fx.py` | The prologue's high-budget pass: ink sparks, debris, smoke, rings, embers and light that leave the paper, and the camera direction (orbits, Dutch angles, pushes) laid over its shots |
| `battle.py` | Acts III and IV, the battle for Feronia, staged from the owner's fight choreography (version 5.1, Scenes 12 to 20): the `brawl` set, the six class fighters, the Wardens, telegraphs, effects and the 78 shots from the shell to the title |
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

All 156 shots sit on one timeline, 10 minutes 51 seconds long. A cut is a list of the parts of that timeline to play, so the same shots serve every version:

| Cut | What it plays | Length |
| --- | --- | --- |
| 0 | The prologue, then the battle: sequences P, Q and R | 7:09 |
| 1 | The prologue, then the whole story: everything | 10:51 |
| 2 | The story without the prologue: sequences A to R | 8:51 |
| 3 | The short cut: cut 2 without the shots marked extended | 7:35 |

The cuts are defined at the end of `cine01.py`. Sequence letters: P is the prologue, A to E are the original screenplay's opening (six lights, Feronia, the camps, the Ashcloak bastion), Q is Act III (Scenes 12 to 16) and R is Act IV (Scenes 17 to 20). A shot's name carries its scene number, so `Q13f` is a shot of Scene 13.

## The battle

`battle.py` follows the choreography beat by beat, and every spoken line is the owner's, word for word. What it adds:

- **Telegraphs** fill before they land, as they do in play: `Tele.circle`, `Tele.cone` and `Tele.rect` show an edge at once and grow a fill until the attack lands, and return the landing time so the hit, the dodge and the cut can be placed on it. Orange is an enemy attack, violet the Weaver's drawn shapes, green the Mender's healing cones.
- **Effects** are made where and when they are needed (`Fx`): sparks, debris, smoke, blasts, dust, bolts, the Line Shot beam and streams of motes. Sparks are made at half the count asked, because every key is Udon data.
- **Freeze frames** introduce each class with a name card and a line, the fighter on the left third, clear of the card.
- **Close-ups** are aimed with `near()`, which works out where a point on a fighter is at that moment (`wpos()`), so an insert of a pistol's chamber or a Heat gauge follows the fighter wherever the fight has taken them.
- The Wardens are hidden until they rise from the soil in Scene 17, and the Groundskeeper until Scene 19.
- `tidy()` makes sure only one subtitle, note and card shows at a time, as the player expects.

## The camera

Each shot has a start and an end camera (position and look-at point), a field of view at each end, an easing curve and a shake. Two more are optional: `roll`, a Dutch angle in degrees at the start and the end, and `orbit`, a swing of that many degrees round the look-at point. A key that repeats the one before it is marked still in the baked data, so the player sets that object once and skips it until it moves again.

## The prologue's flat pictures

The prologue stands in for hand-drawn animation with cut-out shapes on one long wall, filmed head-on. Each of the script's eight pages has its own stretch of wall, 60 m from the next, with small insert pictures above and below it.

- `Ink` in `prologue.py` draws the shapes. Each new shape sits 8 mm nearer the camera than the last, so later shapes cover earlier ones. Unity's depth buffer sorts them the same way.
- Words that stand in the picture, such as a sign or a stamp, are made with `label()`. Unity draws 3D text over everything else, and so does the preview. Nothing can cover words, so a wipe that passes over a sign has to put the sign out as it passes.
- Each page starts at the time the script gives it, and the narrator speaks at 2.9 words a second, the pace that fits those times.

The preview and Unity agree on where things are and when they move. They differ in lighting, because Unity lights the three-dimensional sets with the scene's own sun; in what hides what in those sets, because the preview draws far things first and Unity uses a depth buffer; and in the lettering, because Unity uses its built-in font.

Needs Python 3 with numpy and Pillow, and ffmpeg for video.
