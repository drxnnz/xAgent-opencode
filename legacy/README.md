# Legacy

`script.bat` is the original XAgent Manager 2.2.0 batch prototype.

It is kept for reference only:

- it required typing commands such as `install` and `manage`;
- it wrote a hand-made `agents.json` that OpenCode does not read;
- it rewrote config with `findstr`, which could drop unrelated lines;
- its TUI could not use arrow keys for navigation.

It is superseded by the compiled manager in `dist/xagent.exe`. Do not run the
batch prototype against a config you care about; use the new manager, which
backs up before changing anything.
