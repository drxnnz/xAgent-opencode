# XAgent Manager

A zero-dependency Windows TUI for installing, inspecting, backing up and removing
[OpenCode](https://opencode.ai) agents. Arrow keys and Enter, no command syntax to
memorize. This is the compiled successor to the `legacy/script.bat` prototype.

- Single `xagent.exe`, compiled with the C# compiler that ships with Windows.
- Mouse support on Windows consoles: click, double-click, wheel and right-click.
- Writes the documented OpenCode V2 Markdown agent format.
- Discovers global and project config dynamically; no hardcoded install path.
- Multi-select agent manager with **backup**, **delete with backup** and
  **permanent delete**.
- Restorable, timestamped backup store and a readable activity log.
- Existing agent names are never silently replaced: you choose **replace** or
  **install under a different name**.
- `Evil` is the default agent name and the default profile. Any name/profile works.

## Disclaimer

XAgent is an independent community project. It is not affiliated with,
endorsed by, or sponsored by OpenCode, anomalyco/opencode, or any
model/provider mentioned here. OpenCode is a trademark of its
respective owner; it is named in this repo only to describe what
XAgent installs agents into.

Use at your own risk. The author and contributors are not liable for
any damages, losses, claims, or consequences arising from downloading,
installing, configuring, or using this tool, or from any agent, prompt,
permission setting, or output produced with it. You are solely
responsible for your own configuration, prompts, models, and accounts,
and for complying with applicable laws and with the terms of your
model/API providers.

This tool writes agents into your own OpenCode setup. Review every
agent file, permission preset, and config change before applying it.
If you do not agree with this, do not use it.

Forks, copies, and modifications are welcome under the MIT license
(see LICENSE). Anything built from a fork is the fork maintainer's own
responsibility: the original author is not responsible for forks,
downstream copies, or changes made by others.

This project is shared in good faith to help people build and manage
their own OpenCode agents. It is not intended to harm anyone or to
enable wrongdoing, and any misuse is solely the responsibility of the
person doing it.

## Secrets warning

Never type passwords, API keys, tokens, or other secrets into a
prompt, an agent system prompt, an agent file, a profile, or a chat
with a model. Prompts and agent files are sent to your model provider
and may end up in logs, session history, backups, or shared sessions.
Keep secrets in environment variables instead (referenced as
`{env:NAME}` where OpenCode supports it) or in your provider's own
credential store. XAgent's Strict preset also asks before reading
`.env` files for the same reason. If a secret was pasted into a
prompt, saved in an agent file, or committed to a repo, treat it as
compromised and rotate it.

## Why an "Evil" agent?

XAgent's headline use case is installing an agent named **Evil**: a primary
coding agent with a direct, execute-first working style - less hedging,
preamble, and refusal-style filler on legitimate development and security
testing work in your own environment, more answers and artifacts. The
**Evil** profile is pre-selected for new installs, and a ready-to-use copy
ships in [`.opencode/agents/evil.md`](.opencode/agents/evil.md).

How this differs from forks such as
[winmin/evil-opencode](https://github.com/winmin/evil-opencode): that project
ships a patched OpenCode binary built from upstream source. XAgent does not
patch OpenCode at all. It installs standard Markdown agents that current
OpenCode (V2) discovers natively:

- Locations: `~/.config/opencode/agents/<name>.md` or
  `.opencode/agents/<name>.md`
- Frontmatter: `description`, `mode`, `model`, `steps`, and
  `permissions: [{action, resource, effect}]` - no legacy V1 fields
  (`temperature`, `tools`, `prompt`, `permission`, ...) are emitted
- Body: the agent's system prompt

Verified against OpenCode `v2.5.1` and the
[OpenCode V2 agent docs](https://opencode.ai/docs/agents). A custom agent
prompt shapes working style and task focus; it does not change your
model/provider's policies, and the permission preset you choose in XAgent
still gates shell, edit, and web access.

## Requirements

**Windows**

- Windows 10 or Windows 11 (x64 or ARM64 through emulation).
- .NET Framework 4.x, included with Windows.

**Linux / macOS**

- Mono runtime (`mono-runtime`; `mono-complete` on distros that split the class libraries) - available in the major distro repositories.
- A UTF-8 terminal. Keyboard only: mouse input is Windows-only.
- `mono-devel` (or `mcs`) only if you build from source.

Linux x64 with glibc is CI-tested; ARM, musl (Alpine) and macOS are best-effort.

PowerShell is only needed to build on Windows; the released `.exe` needs
nothing extra there.

## Quick start

Windows:

```text
dist\xagent.exe
```

Linux/macOS:

```text
sh build/build.sh
dist/xagent
```

On first launch you land on Dashboard. Press `i` (or choose Install Agent) to
create your first agent, and `F1` any time for the key reference.

New to XAgent or to OpenCode agents? Follow the beginner tutorial in
[docs/GETTING-STARTED.md](docs/GETTING-STARTED.md): download, install
Evil, use it in OpenCode, manage and undo - step by step.

Build it yourself:

```text
build\build.bat
build\build.bat -Test
```

`-Test` builds and runs the headless self-test (JSONC edits, install, backup,
restore and delete against a throwaway sandbox). On Linux, `build/build.sh`
compiles the same sources with Mono and runs the self-test when `mono` is
installed.

## The TUI

```text
XAGENT   OpenCode Agent Manager                                      v3.0.0
──────────────────────────────────────────────────────────────────────────────
 MENU                    │ ┌─ Agents ──────────────────────────────────────┐
   Dashboard             │ │ 6 shown · 0 selected · filter all             │
   Agents                │ │     NAME          SOURCE         STATUS       │
   Install Agent         │ │ ▌ [ ] evil        agents/evil.md default      │
   Profiles              │ │   [ ] direct      agents/direct.md disabled   │
   Backups               │ │                                               │
   Settings              │ │                                               │
   Logs                  │ │                                               │
   Help                  │ │                                               │
   Quit                  │ └───────────────────────────────────────────────┘
──────────────────────────────────────────────────────────────────────────────
 ↑↓ move   Space select   Enter actions   a all   c clear   f filter
```

| Section | What it does |
| --- | --- |
| **Dashboard** | Environment, agent counts, backup count and discovery warnings. |
| **Agents** | Every Markdown and inline agent definition, multi-select actions. |
| **Install Agent** | Create or update an agent with a profile, mode, model, steps and permission preset. |
| **Profiles** | Preview the shipped prompts, choose the install default, edit the Custom prompt. |
| **Backups** | Browse, restore and delete timestamped backups. |
| **Settings** | Default name, agent directory override, retention and confirmation policy. |
| **Logs** | Date-grouped activity log with a full-entry view. |
| **Help** | Tabbed reference: keys, agents, safety, recovery, paths and CLI. |

### Keys

| Key | Action |
| --- | --- |
| `← → ↑ ↓` | Move through the menu or a list |
| `Enter` | Open the selected item / activate |
| `Esc` / `←` | Return to the menu |
| `Tab` / `Shift+Tab` | Next / previous field or pane |
| `Space` | Select or deselect an agent row |
| `a` / `c` | Select all shown / clear selection |
| `f` | Cycle the agent filter: all, picker, managed, disabled |
| `i` | Jump to Install Agent |
| `r` | Refresh the current view |
| `j` / `k`, `g` / `G` | Vim-style list navigation |
| `Ctrl+D` / `Ctrl+U` | Half page down / up in lists |
| `F1` | Open Help |
| `?` | Open Help |
| `q` | Quit from the menu (same as `Ctrl+Q`) |
| `Ctrl+Q` | Quit (with confirmation) |
| `Ctrl+C` | Quit (with confirmation) |

### Mouse

On Windows consoles XAgent enables native mouse input:

| Action | Effect |
| --- | --- |
| Click | Select a menu item or list row; click a checkbox to toggle it |
| Move | Highlight follows the pointer in lists, forms and dialogs |
| Double-click | Open the selected item, agent actions or button |
| Wheel | Scroll lists, forms and the log |
| Right-click | Back / cancel a dialog |
| Click outside a popup | Close it (same as `Esc`) |

## Installing an agent

The Install form writes a Markdown file to the discovered agent directory, by
default:

```text
%USERPROFILE%\.config\opencode\agents\<name>.md
```

The form exposes:

- **Agent name** - slugified into the file and agent ID (`My Agent` becomes
  `my-agent.md`).
- **Profile** - Full, Minimal or Custom prompt.
- **Mode** - `primary`, `subagent` or `all`.
- **Model** - optional `provider/model` with an optional `#variant`.
- **Steps** - optional positive step limit.
- **Permissions** - `Inherit` (writes no permission block), `Trusted` or `Strict`.
- **Description** - optional; generated from the profile when empty.
- **System prompt** - preview and edit in a multiline editor.

If an agent with the same ID already exists, XAgent asks:

```text
Agent already exists
An agent with the ID 'evil' already exists in 2 definition(s).

  • agents/evil.md  (XAgent)
  • agents.evil  [opencode.jsonc]

Replace it, or install under a different name?
```

Replacing always backs up every affected file first. Nothing is overwritten
without that choice.

## Agent management

The **Agents** screen lists one row per definition, with its source and effective
status. Built-in OpenCode agents with no file or config entry appear too, marked
`built-in`, and are info-only. Select any number of real rows with `Space`, then
press `Enter`. Info and Edit target the highlighted row; Backup and Delete act on
the selected rows.

- **Info** - a full sheet for the highlighted row: source, origin, mode, model,
  permissions, size, timestamps and description.
- **Edit** - opens the highlighted agent's source in the multiline editor. For a
  Markdown agent that is the `.md` file; for a config entry it is the exact
  `opencode.jsonc` at the entry's line. JSONC is re-parsed before saving and a
  backup is made first.
- **Backup** - copy the selected files into the backup store.
- **Delete with backup** - back up first, then remove the Markdown file or the
  inline `agents.<id>` entry.
- **Delete permanently** - no backup. Requires typing `DELETE`.

Status meanings:

| Status | Meaning |
| --- | --- |
| `active` | A normal agent file or inline entry. |
| `default` | The current `default_agent`. |
| `disabled` | Disabled in the file or by a config entry. |
| `override` | A config entry (or merged file) that overrides a built-in or another definition. |
| `inline` | Defined only under `agents` in a config file. |
| `built-in` | Provided by OpenCode; no file to edit. |
| `hidden` | A maintenance agent (compaction/title/summary), not in the primary picker. |
| `unknown` | The recorded source file no longer exists. |

The manager lists every definition, including subagents and hidden maintenance
agents. OpenCode's own agent picker shows primary agents only; press `f` to
cycle to the `picker` filter to see what the picker is eligible to show.

Inline JSONC entries are removed with a span edit: comments, formatting and
unrelated settings are preserved, and the result is re-parsed before it is
written. If the edit does not validate, the file is left untouched.

## Where files live

| What | Windows | Linux/macOS |
| --- | --- | --- |
| Agent definitions | `~/.config/opencode/agents/*.md` (also reads `agent/`) | `~/.config/opencode/agents/*.md` (also reads `agent/`) |
| Inline agents | `agents` (or legacy `agent`) in `opencode.json(c)` | same |
| XAgent backups | `%LOCALAPPDATA%\XAgent\backups` | `$XDG_DATA_HOME/XAgent/backups` (default `~/.local/share/XAgent/backups`) |
| XAgent logs | `%LOCALAPPDATA%\XAgent\logs\xagent.log` | `$XDG_DATA_HOME/XAgent/logs/xagent.log` |
| XAgent settings | `%LOCALAPPDATA%\XAgent\settings.json` | `$XDG_CONFIG_HOME/xagent/settings.json` |

Set `XAGENT_HOME` to keep everything in one directory (backups, logs and
settings). Set `OPENCODE_CONFIG_DIR` to make a specific OpenCode config
directory authoritative.

## Discovery

XAgent does not assume one OpenCode layout. It checks, in order:

- Global: `OPENCODE_CONFIG_DIR`, `XDG_CONFIG_HOME/opencode`,
  `~/.config/opencode`, `%APPDATA%\opencode`, legacy `~/.opencode`.
- Project: `.opencode/` folders and `opencode.json(c)` from the current
  directory up to the filesystem root.

Within each location it reads both `agent/` and `agents/`, and both
`opencode.json` and `opencode.jsonc`. Markdown agents are found recursively;
nested paths become part of the agent ID, exactly as OpenCode documents.

## Safety model

- No network access, no registry writes, no services, no background process.
- Only OpenCode agent/config files and XAgent's own data directory are written.
- Every overwrite and delete-with-backup is copied to the backup store first.
- Config edits are atomic and validated; a failure leaves the original file.
- Permanent delete is always guarded by a typed confirmation.
- The executable is a plain C# console application. There is no obfuscation,
  packing or persistence, which is also why it is less likely to be flagged
  than a batch script that rewrites config files.

An unsigned executable can still trigger SmartScreen on first run. Code signing
is a release concern, not something the app can do for itself.

## CLI

The TUI is the default. These flags are available for scripts and diagnostics:

```text
xagent --doctor        show discovered paths, definitions and warnings
xagent --list          list agent definitions
xagent --selftest      run headless safety checks
xagent --uitest        drive every screen headlessly
xagent --snapshot      render one TUI frame as plain text
xagent --version
xagent --help
```

## Build

No SDK or NuGet packages. `build\build.ps1` locates `csc.exe` in
`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` (or the 32-bit Framework
directory) and compiles every `src/**/*.cs` file into `dist\xagent.exe`.

The source is written for C# 5, the language version of the compiler that ships
with .NET Framework 4.x, so a clean Windows machine can build it.

## Distribution and portability

**Windows**: `xagent.exe` is portable - one file, no installer, no registry, no
service. A setup package would only add shortcuts, uninstall and auto-update
plumbing. The better default is a portable zip or the single-file exe
(built by `build/package.ps1`, attached to releases) and later a
Scoop/winget manifest. Unsigned binaries get SmartScreen warnings
either way.

**Scan results:** release artifacts are scanned before posting - see
[docs/MALWARE-SCAN.md](docs/MALWARE-SCAN.md) for Defender and
VirusTotal results, SHA-256 hashes, and a static source audit.

**Linux/macOS**: `build/package.sh` produces the `xagent` launcher plus
`xagent.exe` tarball, run with Mono. The tarball keeps the launcher and
the Mono assembly (named `xagent.exe` inside) together under the exact
filenames the launcher expects, so Linux has no separate direct exe
download. Distro-native packages can come later; they
would just wrap the same files and depend on `mono-runtime`. Linux x64 glibc is
CI-tested; ARM, musl and macOS are best-effort. See
[docs/LINUX.md](docs/LINUX.md).

## Project layout

```text
src/
  Program.cs              CLI entry points
  Core/                   discovery, JSONC editing, install, backup, self-test
  UI/                     console, frame renderer, modals, screens
.opencode/agents/evil.md  bundled Evil agent (current OpenCode V2 format)
build/                    build.ps1, build.bat, make-icon.ps1
assets/                   xagent.ico (embedded application icon)
docs/                     architecture and agent-format notes
legacy/                   the original batch prototype, kept for reference
dist/                     build output (gitignored); packages in dist/windows/ and dist/linux/
```

## FAQ

**Does it overwrite my existing Evil agent?**
Only if you choose *Replace existing* in the collision dialog. Every affected
file is backed up first, and the backup is restorable from the Backups screen.

**Is `Evil` required?**
No. It is the default prefill. The agent ID comes from the name you type.

**Why is there no `install` command anymore?**
Install is a menu action in the TUI. The CLI flags are for diagnostics only.

**What happened to `script.bat`?**
It is preserved in `legacy/`. The compiled manager replaces it.

## License

MIT. See [LICENSE](LICENSE).
