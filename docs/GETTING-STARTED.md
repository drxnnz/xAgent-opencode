# Getting started

A step-by-step tutorial for first-time users. By the end you will have
installed XAgent, created your first agent (**Evil**), and used it
inside OpenCode. Takes about five minutes.

Inside XAgent, press `F1` (or `?`) at any time for the built-in Help.
Nothing in this tutorial changes your OpenCode config until you
confirm an Install, Edit, Delete, or Restore action.

## Before you start

- OpenCode already installed and working at least once.
- Windows 10/11, or Linux/macOS with the Mono runtime
  (see [LINUX.md](LINUX.md)).
- A terminal window of at least 72 x 20 characters. If text looks
  cut off, make the window bigger.

## Step 1 - Download and run XAgent

Windows:

1. Open the [latest release](https://github.com/drxnnz/xAgent-opencode/releases/latest).
2. Download `xagent-<version>-windows.zip` and extract it anywhere,
   or download the single file `xagent-<version>-windows-x64.exe` if you
   do not want the zip.
3. Run `xagent-<version>-windows\xagent.exe` (or the direct `.exe`).
   No installer, no admin rights needed.

If Windows SmartScreen warns because the binary is unsigned: click
**More info**, check the file hash against
[MALWARE-SCAN.md](MALWARE-SCAN.md), and only then choose
**Run anyway**. An unsigned warning is expected for this tool.

Linux/macOS:

```text
tar -xzf xagent-<version>-linux.tar.gz
./xagent-<version>-linux/xagent
```

Linux is one-archive on purpose: the tarball contains the `xagent`
launcher script and the Mono assembly. The assembly is still named
`xagent.exe` inside (normal for .NET/Mono CLI programs - on Linux it
runs through Mono, it is not a Windows binary). The launcher expects
that exact sibling filename, so the pair stays together inside the
tarball and there is no separate direct Linux exe download.

If it complains about Mono, install the runtime first, for example
`sudo apt install mono-runtime` on Debian/Ubuntu.

## Step 2 - Look around (nothing changes yet)

You land on the **Dashboard**. It shows your config root, agent
directory, agent/backup counts, and any warnings.

Basic keys, everywhere in the app:

| Key | What it does |
| --- | --- |
| Up / Down arrows (or `j` / `k`) | move |
| Enter | open / confirm |
| Esc or Left arrow | back to the menu |
| Tab / Shift+Tab | next / previous field |
| F1 or `?` | Help |
| `q` or Ctrl+Q | quit |

Mouse works too on Windows: click to select, double-click to open,
wheel to scroll, right-click to go back.

## Step 3 - Install your first agent: Evil

1. On the Dashboard, press `i` (Install Agent).
2. Fill in the form. For a first install, use these values:

| Field | Recommended value | Notes |
| --- | --- | --- |
| Agent name | `Evil` | Pre-filled. The lowercase slug `evil` becomes the agent ID. |
| Profile | `Evil` | Pre-filled. A profile only sets the prompt text. |
| Mode | `primary` | Primary agents show in the OpenCode picker. |
| Model | leave blank | Blank means inherit the model OpenCode is using. |
| Steps | leave blank | Blank means no step limit from XAgent. |
| Permissions | `Strict` | See the preset table below. |
| Description | leave blank | Filled in automatically. |
| System prompt | leave as is | Pre-filled from the Evil profile. |

Field keys: Up/Down or Tab moves between fields, Left/Right changes
a choice, Enter edits a value. On the System prompt field, Enter
opens the editor: type your text, `Ctrl+S` saves, `Esc` cancels.

Permission presets:

| Preset | What it means |
| --- | --- |
| Inherit | Writes no permissions block. OpenCode defaults apply. Best quiet default. |
| Strict | File edits allowed; shell commands and web access ask first; `.env` reads ask. Recommended for a first Evil install. |
| Trusted | Shell, edits, and web allowed; `.env` reads and outside-workspace access still ask. For your own machine, after you trust the setup. |

3. Move to the **Install** field and press Enter.

If an `evil` agent already exists, XAgent asks what to do. Choosing
**Replace existing** is safe: every affected file is backed up first.
Choose **Cancel** if you did not expect a collision.

## Step 4 - Use Evil in OpenCode

1. Switch to OpenCode.
2. Run `/reload` so OpenCode picks up the new agent. If Evil still
   does not appear, restart OpenCode.
3. Open the agent picker and select **Evil**.
4. Try a harmless first prompt:

```text
List the files in this project and summarize what it is. Do not edit anything yet.
```

If that works, use Evil like any other primary agent.

## Step 5 - Verify outside XAgent

In a terminal:

```text
xagent --list      list agent definitions (look for evil)
xagent --doctor    show discovered paths and warnings
```

## Day to day: managing agents

Open the **Agents** screen (`g` on the Dashboard, or from the menu).
One row is one agent definition. Useful keys:

| Key | Action |
| --- | --- |
| Space | select / deselect a row |
| Enter | open the action menu |
| `f` | cycle filter (all, picker, managed, disabled) |
| `i` | install a new agent |
| `r` | refresh the list |

From the action menu:

- **Info** - full details for the highlighted agent.
- **Edit** - change the prompt or config. Saves are validated and
  backed up first.
- **Backup** - copy the selected files into the backup store.
- **Delete** - remove, with a restorable backup, or permanently
  (permanent delete requires typing `DELETE`).

## Undoing mistakes: Backups

Open the **Backups** screen, select a backup, press Enter, choose
**Restore backup**. XAgent backs up the current file again before
restoring, so a restore can itself be undone. Backups live under
`%LOCALAPPDATA%\XAgent` on Windows (or `$XAGENT_HOME` if set).

The newest settings live on the **Settings** screen: default agent
name, backup retention days, and an advanced agent-directory
override. Leave the override blank unless you know why you need it.

## Profiles

A profile is just a ready-made prompt. On the **Profiles** screen
you can set the default profile for future installs and edit the
**Custom** profile with your own prompt. Permissions are always a
separate choice (see Step 3).

## Troubleshooting

| Problem | Fix |
| --- | --- |
| SmartScreen blocks the exe | Verify the SHA-256 in [MALWARE-SCAN.md](MALWARE-SCAN.md), then More info, then Run anyway. |
| Evil is not in the OpenCode picker | Run `/reload` in OpenCode or restart it. Confirm Mode is `primary` (subagents do not show in the primary picker). Then run `xagent --doctor`. |
| Screen looks broken or cut off | Resize the terminal to at least 72 x 20. |
| Linux: Mono not found | Install `mono-runtime` (see [LINUX.md](LINUX.md)). |
| Too many permission prompts | Edit the agent and change its Permissions preset, or reinstall with Trusted or Inherit. |
| Dashboard warns about `default_agent` | Your config points to a missing agent. Set `default_agent` in `opencode.jsonc`, or install the missing agent again. |
| Dashboard warns about legacy `~/.opencode` | OpenCode V2 may ignore agents stored there. Reinstall the agent with XAgent, or move the `.md` file to `~/.config/opencode/agents/`. |

More recovery steps are built into the app: Help, then the
**Recovery** tab.

## Command-line quick reference

```text
xagent                  open the interactive manager
xagent --doctor         show discovered paths and warnings
xagent --list           list agent definitions
xagent --selftest       run headless safety checks
xagent --version        print the version
xagent --help           print usage
```

## Next steps

- [AGENT-FORMAT.md](AGENT-FORMAT.md) - exactly what XAgent writes
- [ARCHITECTURE.md](ARCHITECTURE.md) - how the app is put together
- [LINUX.md](LINUX.md) - Linux/macOS specifics
- [MALWARE-SCAN.md](MALWARE-SCAN.md) - scan results and hashes
- In the app: press `F1` for Help (Keys, Agents, Safety, Recovery,
  Paths, CLI, About tabs)
