# Linux

XAgent runs on Linux through [Mono](https://www.mono-project.com/). macOS uses
the same Unix path but is best-effort. The same C# sources are used on Windows;
only the console backend differs.

## Why Mono

Linux has no single preinstalled .NET runtime across distros. Mono is packaged
by the major distributions and can run the .NET Framework-era assembly that
Windows already uses, so one codebase covers both platforms. It is not bundled:
the runtime is a dependency.

## Install the runtime

```text
Debian/Ubuntu   sudo apt install mono-runtime
Fedora          sudo dnf install mono-core
Arch            sudo pacman -S mono
openSUSE        sudo zypper install mono-core
Alpine          apk add mono                  # musl, best-effort
macOS           brew install mono             # best-effort
```

Some distributions split Mono's class libraries. If it complains about
`System.Core`, install `mono-complete` or the matching `libmono-*` package.

To build from source you also need the compiler package (`mono-devel`, `mono-mcs`
or `mono` depending on distro). The prebuilt archive only needs the runtime.

## Build and run

```text
sh build/build.sh
dist/xagent
```

`build.sh` compiles with `mcs` (or `csc`), writes `dist/xagent.exe` and a small
`dist/xagent` launcher, then runs the self-test when `mono` is available. The
launcher resolves symlinks and runs `mono xagent.exe` from the real install
directory.

Create a release archive:

```text
sh build/package.sh
# dist/linux/xagent-3.0.0-linux.tar.gz
```

The release workflow attaches that archive (and the Windows zip) to a tag.

Run the diagnostics directly:

```text
mono dist/xagent.exe --doctor
mono dist/xagent.exe --list
mono dist/xagent.exe --selftest
```

## Where things live

XAgent follows the XDG base directory specification:

| What | Path |
| --- | --- |
| Backups | `$XDG_DATA_HOME/XAgent/backups` (default `~/.local/share/XAgent/backups`) |
| Logs | `$XDG_DATA_HOME/XAgent/logs/xagent.log` |
| Settings | `$XDG_CONFIG_HOME/xagent/settings.json` (default `~/.config/xagent/settings.json`) |

`XAGENT_HOME` overrides all of them and keeps everything in one directory.
Relative `XDG_DATA_HOME` / `XDG_CONFIG_HOME` values are ignored, as the XDG
specification requires absolute paths.

OpenCode itself is discovered at `OPENCODE_CONFIG_DIR`,
`$XDG_CONFIG_HOME/opencode`, `~/.config/opencode`, `%APPDATA%\opencode`-style
paths, legacy `~/.opencode`, and project `.opencode` directories. Both `agent/`
and `agents/`, and both `opencode.json` and `opencode.jsonc`, are read.

Path comparisons are case-sensitive on Unix, matching the filesystem. On
Windows they remain case-insensitive.

## Limitations

- **Mouse input is Windows-only.** On Linux the TUI is fully keyboard-driven
  (arrows, Enter, Esc, Tab, vim keys).
- `Ctrl+C`: if the runtime delivers it as a key, it opens the quit confirmation;
  a SIGINT restores the terminal and exits 130. `q` / `Ctrl+Q` always exits
  through the UI.
- A UTF-8 terminal with ANSI support is required.
- Terminal size comes from `Console.WindowWidth` when available, otherwise
  `COLUMNS` / `LINES`, otherwise 100x30.

## Cross-distro notes

- Supported and CI-tested: Linux x64 with glibc (Ubuntu). ARM, musl (Alpine)
  and macOS are best-effort until they get CI coverage.
- The assembly is portable IL; there is no native Linux binary to rebuild per
  architecture, only the Mono runtime for that architecture.
- Mono package names differ per distro. The runtime is the only runtime
  requirement, though some distros split the class libraries.
- If a distro does not package Mono (for example a minimal container), install
  it from that distro's repository or use the Windows build.
- The Ubuntu CI job in `.github/workflows/build.yml` builds with Mono and runs
  the self-test, UI smoke test and snapshots on every push.

## Packaging later

A distro package would only need to:

1. install `xagent.exe` under `/usr/lib/xagent/` and symlink
   `/usr/bin/xagent` to `/usr/lib/xagent/xagent` (the launcher resolves
   symlinks);
2. depend on `mono-runtime` (or the distro's split BCL package);
3. ship the README and LICENSE.

There is no daemon, no service and no post-install step.
