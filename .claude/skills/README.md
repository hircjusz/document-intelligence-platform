# Vendored Claude Code skills

Committed here because cloud sessions load a repository's `.claude/skills/` but do not add the plugin marketplaces its `.claude/settings.json` declares.

| Skill | Source | Commit | Licence |
|---|---|---|---|
| `react`, `react-hooks` | [full-stack-skills/react-skills](https://github.com/full-stack-skills/react-skills) | `a6fa39628dad510f38173b5e784b64babd31ebfb` | Apache-2.0 (`LICENSE.txt` in each folder) |

`SKILL.md` and `LICENSE.txt` are unmodified copies. To update, copy them again from a newer commit, review the diff and change the SHA here.

`CLAUDE.md` wins where a skill differs: the panel uses Vite (not Create React App) and TanStack Query plus the URL for shared state (not Redux).
