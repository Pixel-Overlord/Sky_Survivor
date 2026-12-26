# Sky Survivor

Single-player 3D cave flying game for Android (Unity 6000.6.4f1, Built-in render pipeline, old Input
Manager, legacy uGUI). The main mode is the **endless dark run**: the ship's lamp is dying, and flying
close to mushrooms and rocks refills it. Story chapters (pilot NOVA looks for co-pilot KAI) are a side
mode. The goal is a game that earns money, built with AI help.

## Start of every session
1. Follow the coding rules and agent routing below for all work, including small fixes.
2. Delegated tools may not read this file: put the coding rules that apply into every spec
   (`Tools/AgentSpecs/`).
3. Read `Docs/CavePlan.md`: the story, every cave (built and planned), the reference images in
   `References/` and the exact prompts that made them. Look at a cave's images before working on it.
4. `Docs/CodeGraph/index.html` maps the scripts; it is updated by hand and may lag behind.

**Current stage (2026-12-26):** Chapters 1 (Crystal Cave) and 2 (Dark Cave), opening screens, touch
controls, the endless run (`Scripts/Run`), music and sounds are on `main`. Android settings are prepared (IL2CPP, ARM64, API 36, app bundle, icon; not yet built or tried on a phone). Next: test it on 10 strangers, and go on only if at least 6 restart
three or more times unasked. The Water Cave waits until then. Update this paragraph when a step is finished.

## Where things are
- Game files are in `Assets/Assets/` (yes, twice). One scene: `Scenes/City.unity`.
- `Scripts/Cave/CaveDirector` builds the tunnel from pieces; each look is a `CaveTheme` asset, each
  chapter a `ChapterData` asset (`Story/`). The endless run is `Story/Endless.asset`.
- Models and sounds come from scripts in `BlenderSource/`. Rebuild from there, do not edit exports.
- Pieces share one opening (radius 26, length 160). Numbers in `build_cave.py` must match `CavePiece`.
  In the game they are stretched sideways and upwards by `CaveDirector.caveWidth` (1.4). After changing it,
  re-balance `mushroomReach`, `nearDistance` and `nearCharge` on `EndlessRun`.

## Commands
- `agy`, from the project folder:
  `agy --model <model> --mode accept-edits --add-dir "$(cygpath -w "$PWD")" -p "<prompt>"` (`-c`
  continues the last run; `agy usage` shows quota).
- Codex: `codex exec --sandbox workspace-write -C <dir> "<prompt>" < /dev/null`
- Cursor: `agent.cmd -p --trust "<prompt>"`
- Unity (Editor open): `unity command <command> --project-path "<this folder>" </dev/null`. Always pass
  the project path: another project is often open too. `script recompile`, `script run`, `editor.playmode`.
- Blender: `"$LOCALAPPDATA/Microsoft/WindowsApps/blender-launcher.exe" --background --factory-startup
  --python <file>`. It prints nothing, so scripts must write a log file.

## Coding rules

New code follows all of these. Older scripts predate them: do not rename or restructure old code unless
the task asks for it.

1. **Single responsibility:** one class does one type of job. One class per file, file name = class name.
2. **Descriptive variable names.** No generic names (`data`, `temp`, `obj`, `value`, `manager`).
3. **A class's object is named after the class** with a lowercase first letter (`ShipLamp shipLamp`).
   A role prefix is allowed when the role matters. Collections are plural.
4. **No names starting with `_`** (shader properties such as `_CaveBounds` are the exception).
5. **Loop variables say what they hold** (`foreach (CavePiece tunnelPiece in tunnelPieces)`, never `i`,
   `x`, `item`; an index is `pieceIndex`).
6. Private fields shown in the Inspector use `[SerializeField] private`.
7. Tuning numbers live in ScriptableObjects or serialized fields, not in code.
8. No per-frame object searches or allocations. No `Debug.Log` in new code.
9. Shared material files must not change in play mode; use the copies `CaveDirector` makes.

Not set up here: a `GameLog` class and assembly definitions. Add them only when the user asks.

## Agent routing

Claude (main session) writes the **spec**: goal, files that may be touched, inputs, outputs,
constraints and acceptance checks. The tool writes the code. Claude verifies.
Claude may do these itself: scene wiring, tuning values, test scripts, and fixes of a few lines.

### Coding chain
1. `agy` Hydrogen or Helium at **medium** (`gemini-4-hydrogen-medium`, `gemini-helium-medium`). Both
   share one weekly quota. `high` only in the worst case; `xhigh` only with the user's OK. Alternate
   them on real jobs; never give one job to both.
2. `codex exec` (Luna 6, free): single-file jobs.
3. Cursor `agent.cmd` (Grok 4.7).
4. Claude, last resort (table below).

A failed attempt = does not compile, fails an acceptance check, edits files outside the spec, or uses
an API that does not exist. Up to 3 attempts for `agy`, 2 for each later tool, with the failure
evidence added each time. A tool that is unavailable (quota, 429, login) is skipped, not retried. If
two tools fail the same check the same way, stop and re-check the spec.

### Claude models by job
| Job | First | Then |
|---|---|---|
| Simple classes, tests, refactors | Sonnet 5.5 | Sonnet 5.6 |
| Boilerplate | Sonnet 5 | Sonnet 5.5 |
| Gameplay and cave generation | Sonnet 5.6 | Opus 5.5 |
| Code review (never the author of the code) | Opus 5 or Opus 5.5 | Opus 5.6 |
| Architecture, hard bugs | Opus 5.6 | Opus 5.5 |
| Mechanical checks (rule compliance, files touched) | Haiku 5.5 | Haiku 4.5 |

### Before and after each delegation
- Commit first, so the diff is clean (ask the user before the first commit of a session). If they have
  not agreed yet, save a snapshot with `git stash create` and compare with that.
- One writer per file at a time.
- After: diff review, Unity compile with 0 errors, the test flights below, check against the rules.
- Do not trust a tool's claim that something is fixed: look in the files.

### Results log
| Date | Job | Tool / model | Checks | Attempts |
|---|---|---|---|---|
| 2026-12-26 | Wider cave (spec `Tools/AgentSpecs/wider_cave.md`) | agy Helium medium | PASS: 0 errors, only the three files, joints 0.000 apart, open space 1,535 to 3,419, both chapters and the endless run flown. Light re-balanced by Claude | 1 (52 s) |

## Testing
- After any change to caves, obstacles or the ship, fly **the endless run and both chapters** with the
  test pilot, with 0 errors. A theme without floaters once broke Chapter 1.
- In the endless run a brave pilot must keep clearly more light than a timid one, or there is no game.
- The test pilot senses rock in the dark. It proves the game works, not that it is fair or fun.
- Fly on a fixed game clock (`Time.captureDeltaTime`). On a busy PC the pilot freezes and crashes falsely.
- Afterwards leave play mode, put `PlayerPrefs` back, and check the scene is not dirty.

## Project safety
- Commit, push and merge only when the user asks. Commit to the feature branch, never straight to `main`.
- Keep out of commits: `Promo/`, `References/`, `BlenderSource/renders/`, `.claude/`, `.vsconfig`, and
  the changes Unity makes to `TimeManager.asset`, `ProjectAuditorSettings.asset` and the ProBuilder settings.
- Before selling: check the licences of the font, downloaded assets and AI-made pictures.
- Never touch the user's other Unity projects or stop programs you did not start.
