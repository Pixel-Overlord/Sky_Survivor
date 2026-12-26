# Spec: wider cave
Unity 6000.6.4f1, C#. Read `CLAUDE.md` (coding rules). Do not run Unity, Blender or git.
Edit only these files: `Assets/Assets/Scripts/Cave/CavePiece.cs`, `Assets/Assets/Scripts/Cave/CaveDirector.cs`,
`Assets/Assets/Scripts/Player/ShipLamp.cs`. Do not rename or reformat existing code. No `Debug.Log`.

## Goal
Players find the tunnel too narrow. Tunnel pieces get wider and taller by one factor while their length and
the size of rocks, spikes, mushrooms and crystals stay the same, so there is about twice the open space.

## CavePiece
- `public float Width { get; private set; } = 1f;` and `public void Widen(float width)`: stores the factor and
  sets `transform.localScale = new Vector3(width, width, 1f)`.
- `public Vector2 EndPoint => endOffset * Width;` (the mesh is stretched, so its bend is too).
- `CenterAt` uses `EndPoint` instead of `endOffset`. `FindWall` and `FindFloor` stay as they are.

## CaveDirector
- New serialized field in the "Pieces" header group, with a tooltip:
  `[SerializeField, Range(1f, 2f)] private float caveWidth = 1.4f;` and `public float CaveWidth => caveWidth;`
- `PlacePiece`: after `Take`, call `piece.Widen(caveWidth)` BEFORE `Physics.SyncTransforms()`, and advance `at`
  by `piece.EndPoint` and `piece.length` instead of the prefab's `endOffset`.
- `PickTunnel`: the planned end uses `p.endOffset * caveWidth`.
- `AddObstacleRow` case 3 (pillars): multiply the random sideways offset by `caveWidth`, and stretch the pillar
  only in height, so it still reaches floor and ceiling: local scale (1, caveWidth, 1). `Take` sets the scale of
  every pooled object each time, so change it on the returned object and then call `Physics.SyncTransforms()`
  only if something later in the same method needs it (nothing does now).
- `AddFloater`: multiply both random offsets (sideways and vertical) by `caveWidth`.
- `MakeFalling`: spikes fall further, so multiply `notice` by `Mathf.Sqrt(caveWidth)`.
- `MoveFarCap`: the cap must still close the tunnel: local scale 80 * caveWidth.
- Nothing else changes: obstacle chances, light radii, piece lengths.

## ShipLamp
- In the story the mushrooms are now further from the middle: where `CloseReach ?? reach` is used, change it to
  `CloseReach ?? reach * CaveDirector.Instance.CaveWidth`.

## Acceptance checks (the reviewer runs them)
1. Compiles with 0 errors and no new warnings. Only the three files changed.
2. Consecutive pieces join without a gap: the next piece starts exactly where `CenterAt(1)` of the last one is.
3. With `caveWidth` 1 the cave is exactly as before.
Finish with a short list of what you changed.
