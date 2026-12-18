# Security

## What XAgent does

XAgent is a local Windows console application. It:

- reads OpenCode configuration and agent Markdown files;
- writes agent files and, when asked, edits `opencode.json(c)` entries;
- stores backups, logs and settings under `%LOCALAPPDATA%\XAgent` (or
  `XAGENT_HOME`);
- makes no network requests, writes no registry keys, installs no services and
  starts no background process.

It does not sandbox or modify OpenCode itself. Permission rules written into an
agent are normal OpenCode permission rules; the agent still runs inside
OpenCode's own permission system.

## Backups

Before an overwrite or a delete-with-backup, the affected file is copied to the
backup store. Restore is available from the Backups screen. Permanent delete is
explicitly labelled and requires typing `DELETE`.

Config edits are span edits validated by a JSONC parser before writing. If
validation fails, the original file is left in place.

## Secrets

Never put passwords, API keys, or tokens in prompts, agent files,
profiles, or chats with a model. They can be sent to your provider
and stored in logs, history, or backups. Use environment variables
(for example `{env:NAME}` where supported) or your provider's
credential store instead. If a secret was pasted or committed, treat
it as compromised and rotate it.

## Scan results

Dated Microsoft Defender and VirusTotal results for release artifacts,
with SHA-256 hashes and a static source audit, are published in
`docs/MALWARE-SCAN.md`. A scan result is evidence, not a guarantee:
verify the hash of your download against that page and against the
digest on the release asset.

## Disclaimer

XAgent is independent and is not affiliated with OpenCode or
anomalyco/opencode. Use is at your own risk; the author and
contributors are not liable for damages or consequences arising from
use or misuse. See the Disclaimer section in `README.md`.

## Reporting a vulnerability

Open an issue with:

- the XAgent version (`xagent --version`);
- the command or screen involved;
- what happened, and whether any config file changed;
- a redacted log excerpt (`%LOCALAPPDATA%\XAgent\logs\xagent.log`).

Do not attach API keys, full config files or private prompts. If the report is
sensitive, say so in the issue and ask for a private channel before sharing
details.

There is no bug bounty.
