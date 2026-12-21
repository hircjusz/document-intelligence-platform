# Project skills

Claude Code loads every `<name>/SKILL.md` here in sessions on this repository, cloud sessions included.

## Ponytail (third-party)

`ponytail*` folders are copied unchanged from [dietrichgebert/ponytail](https://github.com/dietrichgebert/ponytail) `skills/` at v5.4.0, commit `4b36f09c2754e7663f93afe1ee8b79b684e59356` (MIT, see `PONYTAIL-LICENSE`).

To update: check out the new release, copy its `skills/ponytail*` folders over these, review the diff, and update the commit here.

Only the skills are copied. The plugin's hooks (which turn the mode on at every session start and prompt) are not: cloud sessions do not install plugins from `.claude/settings.json`, so the skills load when a request matches their description or when called by name (`/ponytail`, `/ponytail-review`, ...).
