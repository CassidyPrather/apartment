---
name: model-from-photos
description: How objects in the apartment world are modelled - live in one open Blender scene, one small step at a time, each step looked at beside the scan photo, each finished piece sent straight into the open Unity scene. Use when modelling or fixing any object from the reference photos and captures.
---

# Model from photos, live

The target is photoreal: the picture from the scan's own camera should pass for the photo.
The rules (privacy, branding, git) are in the repo `SKILL.md`. This file is how the work goes.

There are no recipes and no build. `blender/apartment.blend` is the source, and it is worked on
by hand, a step at a time, with a look after every step. If a script would make a whole object
in one go, split it.

## The loop

1. `python blender/live.py open` starts Blender in the background with the scene.
2. `live.py find L x0 x1 y0 y1 z0 z1` picks the scan's best close-ups of a spot (plan inches)
   into `Reference/live/find.jpg`. Study those before touching anything.
3. Change **one** thing: `live.py do step.py L231`. It is saved, rendered from that scan frame
   under the room's own lamps, and placed under the photo in `Reference/live/look.jpg`.
4. Open the picture. Name what differs (shape, edge, colour, gloss, wear, light) and fix the
   biggest difference next. Go again until nothing stands out, then look closer.
5. `live.py put <piece>` sends that piece to the open Unity scene. A piece that is already
   there keeps its object, scripts and wiring. `live.py world L231` shows it there.

Order within a piece: big shape, edges and seams, surface, wear and dirt, then its shadow
and contact with what it stands on.

## What makes it read as real

- Surfaces come from scan pixels with the light taken out, or from measured maps, at real
  scale. A flat colour with noise is a placeholder.
- No perfect edges: bevels, sag, gaps, crooked placement, as the photo shows.
- Gloss varies across a surface: fingerprints, wear, dust.
- Printed things get a full, plausible design with parody names, never a sketch.

## Traps

- Unity draws front faces only. Thin sheets need thickness or both sides.
- A freshly put piece is lit from the volumes until the next bake.
- Material names in Blender must match `Assets/Apartment/Materials/<name>.mat`, or a texture
  set `Textures/<name>_albedo/_mask/_normal.png` (mask: R metallic, G occlusion, B height,
  A smoothness).
- Lighting: with Bakery installed, `LampBake.RunBakery(4096,32,64,1.55f,0,5)` bakes each lamp and the
  daylight in one go; without it `LampBake.Run(texels, 2048, samples)` bakes the lamps with Unity. Poll
  `LampBake.Status`, then `blender -b --factory-startup -P blender/pack_lamps.py`, `LampBake.Link(1.6f)`,
  `LampBake.Probes(1.6f)`. `DayMap.Keep()` stores the daylight as plain files that show without Bakery, and
  `LampBake.CleanBakery()` takes Bakery's objects out of the scene before a commit.
- Two surfaces in the same plane flicker in a headset. Keep a decal at least a millimetre off what it sits on.
- A Blender step runs as one block: if it fails halfway, look before the next one.
