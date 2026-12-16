# Art brief

Read `docs/Design.md` first (what the game is, how it looks) and `art/kit.py` (how every model is made). Never edit `art/kit.py`; if something is missing, write a helper in your own file.

**How it works.** A model file is `art/models/<file>.py`. It starts with

```python
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from kit import *
```

and builds models with `Model(name)`, `.part(...)`, primitives, `.save()`. Run it with `blender -b --factory-startup --python art/models/<file>.py -- <optional name filter>` and look at `build/art/<name>.png` with the Read tool. `BT_SIZE=900` gives bigger previews. Wrap each model in a function and only build it if `wanted(name)`.

**Conventions.** Metres, Z up, front faces -Y. Origin at the middle of the footprint on the ground (z = 0), unless the list says otherwise. Anything that moves is its own Part with the pivot where it turns, named exactly as listed. Part names are lower case.

**Style.** Chunky toy town. Exaggerate: thick frames, fat bevels (2 to 6 cm on furniture, up to 15 cm on buildings), slightly tapered or leaning shapes, nothing perfectly straight. Two or three strong colours per object from the palette `C`, one accent. Break up big flat faces (planks, trims, stripes, patches, `cuts=` so the baked shadows have vertices to live on). Use `paint()` for gradients: a little darker and warmer near the ground. Signs are real raised lettering, big enough to read from 25 m. Put `mat=WOOD` on wood, `METAL` on metal, `KNIT` on knitted things, `WOOL` on fur and yarn, `ROPE` on twine, `NEON` with `glow` on tubes and bulbs, `GLASS` on glass.

**Cosy parts.** Where the list says *cozy*, add a Part named `cozy`: a knitted cover over part of the object (sweater, scarf, hat, leg warmers) in two or three stripes of bright colours with a ribbed hem, `mat=KNIT`, sitting 2 to 4 cm outside the surface below so nothing pokes through. The game hides it and pops it on as a reward.

**Budget** (triangles): buildings 4k to 14k, vehicles 4k to 9k, small props under 1.5k, tools under 3k, curios under 2.5k, creatures under 6k. The kit prints the count.

**Quality bar.** This is the whole look of a game that will be advertised with screenshots. Look at your previews at `BT_SIZE=900`, from at least two angles for big things (`save(view=(turn, tilt))`), compare them with each other, and redo what looks like programmer art: plain boxes, floating pieces, unreadable shapes, z-fighting, gaps, lettering that sinks into a board or faces the wrong way. Expect three or more rounds per model.
