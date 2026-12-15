# Dollhouse face generation brief

Use this for Google / external gens and any outsourced image prompts.

## Format

- **PNG with alpha** (RGBA). Not JPEG.
- Outside the modular steel I-beam frame: **fully transparent**.
- Window glass: **fully transparent** (preferred) **or** solid hot magenta `#FF00FF` only.
- Do **not** fill voids with black — black is a scene color (beams, TVs, furniture).

## Multiple skins per room (optional)

- Primary leaf: `{stem}_ext` / `_L` / `_R` / `_int` (variant 1).
- Extra skins: `{stem}_v2_ext`, `{stem}_v3_ext`, … (same face suffixes).
- At **build time** the game cycles variants and stores the pick on the room (save/load sticky).
- Place extras with: `install_google_office_face.py --stem loft_condo_10x1_v2 --cells 10 --src PATH.png --no-magenta-key`

## Chroma safety

- `#FF00FF` is the **only** removal color if alpha cannot be authored.
- Never use `#FF00FF` on furniture, fabrics, art, neon, flowers, or steel.
- Never post-process by deleting “dark” or black pixels.

## Aspect / size

Target leaf = **cells × 128** px (1 floor):

| cells | size | strip aspect |
|------:|------|-------------:|
| 3 | 384×128 | 3:1 |
| 4 | 512×128 | 4:1 |
| 5 | 640×128 | 5:1 |
| 6 | 768×128 | 6:1 |
| 8 | 1024×128 | 8:1 |
| 9 | 1152×128 | 9:1 |
| 10 | 1280×128 | 10:1 |
| 12 | 1536×128 | 12:1 |
| 14 | 1792×128 | 14:1 |

**Important:** A generator canvas (e.g. 16:9) can be larger than the room. Do **not** fill that canvas with the room. Draw the complete I-beam module at the **strip aspect** above, and leave the rest of the canvas **transparent**. We crop the opaque strip and place it at cells×128 — no stretch.

## Style

- Straight-on dollhouse cutaway, one floor, one I-beam module.
- Warm inviting interiors; tier color richness by Base / Mid / Upper.
- No people, no text, no stacked duplex unless the room is truly multi-story.