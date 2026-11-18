# Telegraph art tools

The telegraphs' look lives in three places that have to agree:

| File | What it holds |
| --- | --- |
| `tele.py` | The twelve tiles as code, each source's widths and colours, the shape maths, and a Python copy of the shader |
| `Assets/Edenward/Shaders/EwTelegraphCore.cginc` | The same picture for Unity |
| `Assets/Edenward/Editor/EwProvingGroundBuilder.cs` | The widths and colours it gives each source, and the test ground's formula |

```
python3 make_tiles.py sheet.png        # write the 12 tiles to Assets/Edenward/Art/Telegraphs, and a magnified sheet
python3 preview.py sheets outdir       # sources.png, sizes.png, life.png, hills.png, slope45.png
python3 preview.py video out.mp4       # telegraphs filling, landing and clearing on the hills, then on the 45 degree slope
```

`make_tiles.py` overwrites the PNG files. Once the tiles are repainted by hand, do not run it again, or copy the hand-painted files back afterwards.

The preview projects each telegraph straight down onto a low-poly field, as the Unity projector does, and leaves ground steeper than about 70 degrees clear. `hills.png` and `slope45.png` are the checks that a telegraph stays readable on rolling ground and on a slope of exactly 45 degrees.

Needs Python 3 with numpy and Pillow, and ffmpeg for the clip.
