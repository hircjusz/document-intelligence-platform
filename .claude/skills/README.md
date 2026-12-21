# Project skills

Claude Code loads every `<name>/SKILL.md` here in sessions on this repository, cloud sessions included.

## Ponytail (third-party)

`ponytail*` folders are copied unchanged from [dietrichgebert/ponytail](https://github.com/dietrichgebert/ponytail) `skills/` at v5.4.0, commit `4b36f09c2754e7663f93afe1ee8b79b684e59356` (MIT, see `PONYTAIL-LICENSE`).

To update: check out the new release, copy its `skills/ponytail*` folders over these, review the diff, and update the commit here.

Only the skills are copied. The plugin's hooks (which turn the mode on at every session start and prompt) are not: cloud sessions do not install plugins from `.claude/settings.json`, so the skills load when a request matches their description or when called by name (`/ponytail`, `/ponytail-review`, ...).

## Vercel React best practices (third-party)

`vercel-react-best-practices` is copied unchanged from [vercel-labs/agent-skills](https://github.com/vercel-labs/agent-skills) `skills/react-best-practices/` at commit `18e8440f8e9eebe072fe1617bf19af957e942a97` (skill version 1.0.0). Upstream declares MIT in `SKILL.md` and its README but ships no licence file. The folder holds only Markdown and a metadata file, no scripts.

It is written for Next.js as well as React. Which rules do not apply to our Vite panel is in `CLAUDE.md`, under "React components (web panel)", so the copy can stay identical to upstream.

To update: copy the folder from a newer commit over this one, review the diff, update the commit here, and check that the exceptions in `CLAUDE.md` still name the right rules.
