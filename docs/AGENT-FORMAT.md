# Agent format

XAgent writes the documented OpenCode V2 agent format. This file records what
it writes and why.

## Locations

OpenCode discovers Markdown agents globally and per project:

```text
~/.config/opencode/agents/<name>.md
.opencode/agents/<name>.md
```

A nested path becomes part of the ID:

```text
.opencode/agents/team/reviewer.md  ->  team/reviewer
```

An explicit `name` in frontmatter overrides the path-derived ID. XAgent does not
write `name`; the file name is the ID.

Inline agents live under `agents` in any config file:

```jsonc
{
  "agents": {
    "reviewer": { "description": "Reviews changes", "mode": "subagent" }
  }
}
```

## Markdown shape

```markdown
---
description: "XAgent-managed agent (Evil profile)"
mode: primary
model: opencode/muse-ember-1.1-free
steps: 50
permissions:
  - action: shell
    resource: "*"
    effect: allow
---

You are XAgent, a direct, answer-first coding agent.
...

<!-- xagent:managed v3.1.1 -->
```

The body is the agent's system prompt. The trailing HTML comment is the managed
marker used by the collision dialog and the agent list. It has no effect on
OpenCode.

## Fields XAgent writes

| Field | When | Notes |
| --- | --- | --- |
| `description` | always | Quoted YAML string, max 200 characters. |
| `mode` | always | `primary`, `subagent` or `all`. |
| `model` | optional | `provider/model` with optional `#variant`. |
| `steps` | optional | Positive integer. |
| `permissions` | optional | Only for the Trusted or Strict preset. |
| body | always | The selected profile or custom prompt. |

XAgent does not write legacy V1 fields such as `temperature`, `tools`,
`permission`, `maxSteps` or `disable`.

## Profiles

| Profile | Purpose |
| --- | --- |
| **Evil** | Default. Direct, low-friction, execute-first working style with minimal hedging. |
| **Full** | Format, tool-loop, craft and behavior guidance for coding work. |
| **Minimal** | A short, low-noise prompt. |
| **Custom** | Your own prompt, editable in Profiles or the Install form. |

Profiles shape tone and working style only. They do not grant capabilities.

## Permission presets

| Preset | What is written |
| --- | --- |
| **Inherit** | No `permissions` block; OpenCode's own defaults apply. |
| **Trusted** | Allow shell, edit and webfetch; ask for `.env` reads and external directories. |
| **Strict** | Ask for shell and webfetch; allow edit; ask for `.env` reads and external directories. |

Permission rules are ordered; the last match wins in OpenCode.

## Naming

The agent name is slugified:

```text
Evil            -> evil
My Agent!       -> my-agent
A__B  C         -> a-b-c
```

ASCII letters and digits are kept, everything else becomes `-`, runs collapse,
and the result is trimmed. `Evil` is the default prefill and the default
profile name; any other name or profile works the same way.

A ready-to-install Evil agent in this format ships at
`.opencode/agents/evil.md` (Strict permissions). Copy it to
`~/.config/opencode/agents/evil.md` for all projects, or install it through
XAgent with the Evil profile and your preferred permission preset.

## Collisions

Before writing, XAgent searches every discovered definition for the same ID.
If any exist, the install flow offers:

1. **Replace existing** - every matching definition is backed up and removed,
   then the new Markdown file is written. This can migrate an inline agent to a
   managed file.
2. **Create with a different name** - the user enters a new name and the check
   repeats.
3. **Cancel.**

Unmanaged agents (no managed marker) default to the rename option; XAgent files
default to replace.

## Inline entries

Deleting an inline agent uses a span edit on the config text:

- comments and formatting survive,
- only the selected `agents.<id>` member and one adjacent comma are removed,
- the result is re-parsed before it is written.

The install path never rewrites `opencode.json(c)`; it only writes Markdown.
Config edits happen only through explicit backup/delete actions.
