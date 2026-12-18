# Contributing

Thanks for helping. This project deliberately has no external dependencies and
targets the C# compiler that ships with Windows, so a clean Windows machine can
build it.

## Build and test

```text
build\build.bat
build\build.bat -Test
```

`-Test` runs `xagent --selftest`, which exercises the code paths that can lose
user data: JSONC span edits, Markdown agent parsing, install, backup, restore and
delete. The test runs in a temporary directory; it never touches your real
OpenCode config.

For UI work, `xagent --snapshot <section>` renders one frame as plain text. It is
the quickest way to check layout changes without a console. `xagent --uitest`
drives every screen with safe keys to catch crashes in draw and key handling.

## Code style

- C# 5 only: no string interpolation, `?.`, `nameof`, expression-bodied members,
  pattern matching or tuples. The bundled `csc.exe` does not support them.
- No NuGet packages. If a new dependency seems necessary, open an issue first.
- Keep the TUI monochrome: white/gray text, red only for destructive actions,
  amber only for warnings.
- Every screen must be drawable at 72x20 and survive an empty agent/config list.
- Destructive actions need a confirmation and a backup path unless the user
  explicitly chose permanent delete.
- Text style: no em dashes anywhere in this repo - docs, comments, UI strings
  and agent prompts included. Use a plain hyphen when a dash is needed.
  `build/check-no-emdash.sh` enforces this in CI.

## Adding a screen

1. Derive from `XAgent.UI.Screen`.
2. Implement `Title`, `Draw`, `HandleKey` and (optionally) `OnEnter`, `Hints`,
   `HandleMouse` and `VimNavigation`.
3. Register it in `App`'s screen list.
4. Check it with `--snapshot <Title>` and drive it with `--uitest`.
5. Keep `Esc`/`←` behavior: the App returns to the menu when the screen does not
   consume the key.

For mouse support, store the row rectangles you draw during `Draw` and hit-test
them in `HandleMouse`. Return `true` only when the event was consumed. List
screens should set `VimNavigation` to `true`.

## Pull requests

- One topic per PR.
- Include a before/after note or a snapshot for UI changes.
- Run the self-test before pushing.
