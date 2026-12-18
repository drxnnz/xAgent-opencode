# Architecture

## Goals

1. Never lose a user's agent or config.
2. Work with future OpenCode layouts instead of one hardcoded path.
3. Be inspectable: no network, no hidden persistence, no obfuscation.
4. Build on a clean Windows machine with the bundled C# compiler.

## Layers

```text
src/
  Program.cs          CLI dispatch (TUI, doctor, list, self-test, snapshot)
  UI/
    App.cs            state, navigation, frame composition, modal host
    Terminal.cs       raw console, alternate screen, UTF-8, ANSI/VT
    Frame.cs          full-screen cell buffer and box drawing
    Theme.cs          monochrome palette
    TextUtil.cs       fitting, wrapping, sizes, path shortening
    Modals.cs         menu, input, typed confirmation, multiline editor
    Screens/          one class per section
  Core/
    OpenCodeEnvironment.cs   path discovery and config summary
    AgentRepository.cs       Markdown + inline agent discovery
    Jsonc.cs                 JSONC parser with source spans
    Installer.cs             agent content and install transaction
    AgentOperations.cs       backup/delete orchestration
    BackupService.cs         timestamped backup store and restore
    Settings.cs              user preferences
    TextFile.cs              BOM-aware atomic text writes
    AppLog.cs                rotating log
    SelfTest.cs              headless verification
```

`Core` has no console dependency and is what the self-test exercises. `UI` owns
all terminal state. `Program` decides which mode to run.

## Startup

1. `AppPaths` resolves `XAGENT_HOME` (default `%LOCALAPPDATA%\XAgent`).
2. Settings are loaded from `settings.json`; a broken file falls back to
   defaults.
3. `App` creates the screens, discovers the OpenCode environment, and selects
   the Dashboard.
4. Backups older than the retention setting are pruned.
5. `Terminal` enters the alternate screen and the key loop starts.

## Discovery

`OpenCodeEnvironment.Discover(cwd, agentDirOverride)`:

- Adds global roots in order: `OPENCODE_CONFIG_DIR` (authoritative when set),
  `XDG_CONFIG_HOME/opencode`, `~/.config/opencode`, `%APPDATA%\opencode`,
  legacy `~/.opencode`.
- Walks from the current directory to the filesystem root and adds project
  roots that contain `.opencode` or `opencode.json(c)`. They are kept
  farthest-first so nearer project config wins when values are merged.
- For every root, considers `agent/` and `agents/`, and `opencode.json` and
  `opencode.jsonc`.
- Chooses a primary config directory and primary agent directory. The agent
  directory can be overridden in Settings.
- Reads `default_agent` and `instructions` from every config, accumulating
  warnings for duplicate configs or parse errors.

Everything downstream consumes the snapshot; no other component invents paths.

## Agent model

`AgentRepository` returns one `AgentRecord` per definition:

- a Markdown file (`agents/<id>.md`, nested IDs allowed), or
- an inline entry (`agents.<id>` or legacy `agent.<id>`).

Records from both sources can share an ID. The UI shows them separately and
marks Markdown rows as `override` when an inline entry merges with them. Actions
therefore operate on concrete definitions, not on a guessed merged object.

Frontmatter is read with a small YAML subset parser (flat scalars, block scalars,
permission list counting). The body is kept verbatim.

## Safety invariants

- **No write without a read.** Every mutation operates on the current file text.
- **Atomic writes.** `TextFile.WriteAtomic` writes a temporary file in the same
  directory, flushes it, then `File.Replace` or `File.Move`.
- **Encoding preservation.** BOM and UTF-16/UTF-32 encodings survive edits.
- **Validate before write.** JSONC edits are re-parsed; Markdown content is
  parsed by the same reader that discovers agents.
- **Backup before destructive change.** Overwrite and delete-with-backup copy
  the source first. The backup directory carries `meta.json` with the original
  path, agent IDs, reason and timestamp.
- **Permanent means permanent.** It is labelled, requires typing `DELETE`, and
  is the only path that skips the backup.

## JSONC span editing

`JsoncDocument` is a parser that records `Start`/`End` offsets for every value
and member. Removing a member:

1. Find the last member with the requested key.
2. If it has a trailing comma, delete from the member start through the comma.
3. Otherwise delete the previous member's comma through this member's end.
4. Re-parse the result and reject it if invalid.

Comments and strings are tokenized correctly, so `https://...` inside a string is
not mistaken for a line comment. The rest of the file is byte-for-byte
unchanged.

## Backups

Each backup is a directory:

```text
%LOCALAPPDATA%\XAgent\backups\20261218-030738-123_evil_a1b2\
  meta.json
  payload\
    evil.md
```

`BackupService` lists by reading `meta.json`, restores by copying the payload
back atomically, and creates a `pre-restore` backup of the current file before
restoring. Backups are independent of the current config state.

## TUI

`Frame` is a fixed-size character buffer where each cell has a character and a
tone. A frame is fully repainted on every keypress; there is no incremental
damage tracking. This is simple and avoids stale artifacts. `Terminal` enables
VT processing on Windows 10+, uses the alternate screen and hides the cursor;
if VT is unavailable it falls back to plain repaint without colors.

Layout is composed in `App.BuildFrame`:

- header and rule,
- left menu (with environment summary),
- content box for the active screen,
- footer hints and status.

Screens receive an inner `Rect` and never write outside it by construction
(`Frame` clips). Modals are drawn on top of the current frame by `App.RunModal`,
which owns a nested key loop.

## Input

`Terminal` opens the alternate screen, enables `ENABLE_MOUSE_INPUT` and
`ENABLE_WINDOW_INPUT`, and disables QuickEdit while the TUI is running. The
previous console mode is restored on exit. Input arrives as `KEY_EVENT`,
`MOUSE_EVENT` and window-size records through `ReadConsoleInput`; when native
input is unavailable it falls back to `Console.ReadKey`.

`InputEvent` carries either a key, a mouse event or a resize. `App` dispatches
keys to the focused menu or screen and hit-tests mouse events against the menu
and content pane. Mouse moves update a hover index (or the list cursor) without
switching screens; a redraw only happens when the hover target actually changes.
Screens implement `HandleMouse` and record the row rectangles they draw; modals
own a nested loop and implement their own mouse handling. Mouse coordinates are
frame-relative: console buffer coordinates are adjusted by the visible window
origin.

Keyboard navigation adds vim-style list keys (`j/k/g/G`, `Ctrl+D/U`), `Tab`
focus, `F1` help and `Ctrl+Q` quit on top of the arrow-key baseline.

## Platform

Windows and Unix share everything except terminal I/O and path conventions:

- `AppPaths` owns the OS differences. Windows uses `%LOCALAPPDATA%\XAgent`.
  Linux/macOS follow XDG: data in `$XDG_DATA_HOME/XAgent`, settings in
  `$XDG_CONFIG_HOME/xagent`. `XAGENT_HOME` overrides both. Path comparisons are
  case-insensitive on Windows and case-sensitive elsewhere.
- `Terminal` uses `ReadConsoleInput` and console modes on Windows. On Unix it
  uses ANSI output and Mono's `Console.ReadKey`; mouse input is Windows-only.
  A SIGINT handler restores the alternate screen before exiting.
- Everything else (discovery, JSONC, install, backups, screens) is
  platform-neutral.

Windows is the primary validated target. The Ubuntu CI job builds the same
sources with Mono and runs the self-test, UI smoke test and snapshots.

## Testing

`xagent --selftest` runs in a temporary sandbox:

- JSONC parsing and span removal (including `//` inside strings),
- slug generation,
- generated Markdown frontmatter,
- modal drawing and key handling,
- environment discovery with an explicit config directory,
- install, collision refusal, replace-with-backup,
- config entry backup and removal with comment preservation,
- restore, and permanent file delete,
- BOM detection and preservation.

`--doctor`, `--list`, `--uitest` and `--snapshot` cover read-only integration,
screen key handling and layout.

## Non-goals

- Modifying OpenCode's binary or source.
- Bypassing OpenCode permissions.
- Network features, telemetry or auto-update.
- Managing anything outside agent definitions and their backups.
