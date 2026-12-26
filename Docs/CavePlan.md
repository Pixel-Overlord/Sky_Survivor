# Cave plan

What each cave is, where its reference images are, and how they were made. Read this before any cave,
ship or art work. Rules and AI tool routing are in `CLAUDE.md`.

## Where the project stands
- **Main mode:** the endless dark run. "Your light is dying. Fly close to danger to keep it alive."
- **Next step:** test it on 10 strangers. Go on only if at least 6 restart three or more times unasked.
- **New caves wait until that test passes.** Water is next in the story.

## Story
Pilot NOVA flies a lost two-seat rescue ship into a living cave, following a distress signal from co-pilot
KAI. Amber light always means crew; the ship's rear seat is empty. Names are placeholders the user has not
confirmed. Chapter 1 ends at KAI's beacon. Chapter 2 ends at KAI's empty ship: cockpit open, engine still
warm. A voice that sounds like KAI may not be KAI.

## The caves
Every cave must play differently, not only look different. All of them reuse the same tunnel pieces.

| Cave | Look | How it plays | State | Images in `References/` |
|---|---|---|---|---|
| Crystal (chapter 1) | Blue-grey rock, cyan crystals | Learn to fly, boost and dodge | Built | `Cave_initial_Image`, `Props_crystal` |
| Dark (chapter 2, endless run) | Near black, green mushrooms | The ship's lamp fades; mushrooms refill it; ceiling spikes fall | Built | `Cave_dark`, `Props_dark` |
| Water (chapter 3) | Flooded floor, waterfalls, teal rock | Fly above the water, never under it. Skimming gives boost; waterfalls push the ship down | Planned | `Cave_water`, `Props_water` |
| Jewel (chapter 4) | Purple rock, gold veins, gems | Many coins, the best ones in risky gaps | Planned | `Cave_jewel`, `Props_jewel` |
| Volcanic (chapter 5, finale) | Black rock, lava river, falling fire | Dodge fireballs; a glow marks where each lands | Planned | `Cave_volcanic`, `Props_volcanic` |
| Starry | Indigo, glow-worm ceiling | Calm and wide, star trails to follow for combos | Idea, no chapter yet | `Cave_starry`, `Props_starry` |

Decisions made by the user:
- In the dark cave the ship's headlight is the only main light. No light from nowhere.
- Tunnels must feel roomy for a normal player (`caveWidth` 1.4).
- The old city, buildings and walls stay switched off.

### Adding a cave
1. Look at its two images. They set the look; Blender sets the real sizes.
2. Model its props with a script in `BlenderSource/` (see `build_dark.py`). AI pictures are guides only.
3. Make a `CaveTheme` asset (colours, lights, lamp, floaters, extra tunnels) and a `ChapterData` asset
   (theme, length, goal, story lines), then link it as `next` of the chapter before.
4. Write a spec for new behaviour and delegate it (see `CLAUDE.md`).
5. Fly every chapter and the endless run.

## Reference images
They are in `References/` (75 MB, not in git, so only on the user's computer:
`D:\Games - Unity\Casual Games\Sky survivor\Sky Survivor\References`). All are PNG.

| Image | What it is | Made with |
|---|---|---|
| `Cave_initial_Image` | Main look: crystal cave | Gemini, prompt 1, by the user |
| `Cave_tunnel_pieces` | Six tunnel sections | Gemini, prompt 2 |
| `Cave_dark`, `_jewel`, `_starry`, `_water`, `_volcanic` | One look per cave | Gemini, theme prompt |
| `Props_crystal`, `_dark`, `_jewel`, `_starry`, `_water`, `_volcanic` | One prop sheet per cave | Gemini, props prompt |
| `Plane_folding_wing_v1` | First jet idea, not used | Gemini |
| `Ship_concept_v2` | **The ship's final design.** The Blender ship must match it | Gemini, ship prompt |
| `Ship_blender_v1`, `_v2` | Renders of our own model | Blender, `build_ship.py` |

Other pictures: the four story pictures in `Assets/Assets/Story/Images` are Blender renders from
`BlenderSource/build_story.py`. `Promo/` holds the LinkedIn video and reel with their edit scripts, and four
clips from Google Flow.

## How the images were made
- **Tool:** Gemini in the user's own Chrome (Claude in Chrome), with their permission. Ask again before
  using their account, and never enter passwords.
- **One prompt at a time, in one chat**, so the style carries over. Several at once get merged or skipped.
- **Say what to leave out** ("No mushrooms", "No gems"), or things from the last image leak in.
- **If the style drifts,** attach the best image and add "Match this image's style exactly".
- **Long prompts sometimes failed** when the service was busy. A shorter version, or a new chat with the
  crystal image attached, worked better.
- Save each result in `References/` with the naming above.

### Prompt 1: main look
> Create a concept art image for a cave level in a 3D arcade flying game. Use the attached screenshot as the
> reference for the plane's design and the game's overall visual style. Scene: a small red plane flies at high
> speed through a huge natural cave tunnel, seen from a third-person chase camera behind and slightly above it.
> The plane is small in the frame, with a clear flight path ahead. Environment: chunky, faceted dark blue-grey
> rock walls, large stalactites and stalagmites as obstacles, and clusters of glowing cyan crystals lighting the
> walls. Warm golden daylight comes from the distant exit, with light mist for depth. Style: stylized low-poly 3D
> game art, large simple shapes, clean silhouettes, flat matte materials, minimal small detail. It must look
> achievable in a real-time Unity game. Obstacles must stand out clearly from the background. Wide 16:9 image. No
> text, no UI, no logos, no watermark.

For new images, attach `Ship_concept_v2.png`: the red plane is no longer in the game.

### Prompt 2: tunnel pieces (needed only once)
> Using the exact same rock style, crystals and colors, create a modular asset sheet with 6 separate cave tunnel
> sections: straight, gentle left bend, gentle right bend, narrow squeeze, split path, and exit opening. Show each
> section as a separate 3D model in the same three-quarter view from above, with part of the near wall cut away so
> the interior is visible. All sections have the same scale and the same round opening at each connecting end.
> Arrange them in an evenly spaced 3 by 2 grid. Plain light grey background, soft even lighting, no fog, no plane,
> no text, 16:9.

### Theme prompt: one look per cave
> Using the exact same tunnel shape, camera angle, plane design and low-poly art style as the first cave concept
> image in this chat, create a new version of the cave with a different theme. Change only the materials, props,
> lighting and hazards. Keep the flight path clear and the obstacles easy to see. Wide 16:9, no text, no UI.
> Theme: [THEME]

- **Dark:** Pitch-dark cave with near-black rock, lit only by the plane's headlight beam and a few faint green
  glowing mushrooms. No cyan crystals. Tense and mysterious.
- **Jewel:** Treasure cave with purple rock, gold veins, and huge clusters of diamonds, rubies and emeralds
  sparkling on the walls. No mushrooms. Rich and magical.
- **Starry:** Deep indigo cave whose ceiling is covered in thousands of tiny blue-white glow-worm lights, like a
  night sky full of stars. No gems, no mushrooms, no large crystals. Wide, calm and dreamy.
- **Water:** Flooded cave with calm turquoise water covering the whole floor, thin waterfalls falling from the
  ceiling, wet teal rock and light ripples on the walls. The plane flies just above the water, leaving spray
  behind it. No glow-worms, no gems.
- **Volcanic:** Volcanic cave with black rock, glowing orange cracks, a lava river below, and flaming rocks falling
  from the ceiling with bright trails. No water. Hot and dangerous.

### Props prompt: one sheet per cave
> Using the same faceted low-poly style and colors as the [CAVE] image in this chat ([COLOURS]), create a prop sheet
> with these separate objects: [OBJECTS]. Show every object in full from a straight front view, at consistent scale,
> with clear space between them and no overlap. Plain light grey background, soft even lighting, no plane, no cave,
> no text, 16:9.

- **Crystal** (dark blue-grey rock, glowing cyan crystals): 3 stalactites, 3 stalagmites, 2 rock pillars, 3 glowing
  cyan crystal clusters, 2 fallen boulders.
- **Dark** (near-black rock, green glowing mushrooms): 3 near-black stalactites, 3 near-black stalagmites, 4 clusters
  of glowing green mushrooms in different sizes, 1 rock ledge with mushrooms on it, 2 fallen boulders.
- **Jewel** (purple rock, gold veins): 2 purple stalactites and 2 purple stalagmites with gold veins, 1 large diamond
  cluster, 1 ruby cluster, 1 emerald cluster, 1 mixed gem cluster, 1 pile of gold coins, 1 open treasure chest,
  1 single gold coin.
- **Starry** (deep indigo rock, tiny blue-white lights; mid grey background): 3 indigo stalactites dotted with tiny
  glow-worm lights, 2 plain indigo stalagmites, 2 ceiling rock panels covered in glow-worm lights, 3 bunches of
  hanging glow-worm threads, 1 glowing star-shaped pickup, 1 indigo boulder.
- **Water** (wet teal rock, turquoise water): 2 wet teal stalactites with dripping water, 2 rocks rising out of a small
  patch of water, 2 stalagmites with water around the base, 1 thin tall waterfall, 1 wide waterfall, 1 water splash,
  1 square tile of low-poly water surface, 1 mossy boulder.
- **Volcanic** (black rock, glowing orange cracks): 2 black stalactites and 2 black stalagmites with glowing orange
  cracks, 3 falling flaming rocks with fire trails in different sizes, 1 lava fall, 1 square tile of low-poly lava
  surface, 1 lava splash, 1 glowing round impact warning mark on rock, 1 black boulder.

### Ship prompt
> Generate one image: a concept sheet of a futuristic two-seat rescue spacecraft for this game, faceted low-poly
> style, not a fighter jet. Smooth flat wedge-shaped body with a sharp nose, no tail fins. Long glass canopy with a
> pilot in the front seat and an EMPTY rear seat. Two swept blade-like wings floating slightly away from the body on
> glowing round energy joints. Pearl white hull, dark graphite mechanical parts, warm AMBER glowing engines, joints
> and light strips. No cyan, blue or red. Left, large: three-quarter view from behind and above, wings spread. Right,
> three small views from directly behind, stacked: cruise with wings spread; boost with wings folded flat along the
> body, much narrower, long amber trail; dodge, banked sideways with amber side thrusters firing. Simple shapes, clean
> silhouette, plain light grey background. No weapons, no text, 16:9.

### Google Flow clips (for the videos only)
Our own Blender render was the first frame, and each prompt ended with: "Keep the exact low-poly flat-shaded art
style and the same ship design. No text, no people added." Each 4-second clip cost 12 credits. About 1,002 were
left on 2026-12-26. Flow's visible watermark must stay.
