# Client profiles (AI and Media) and the state command

Roda works with any AI program through a client profile: one small JSON file per program. Roda holds no AI account,
password or API key, and sends nothing to an AI by itself. The same file, read the same way, is how a room's list of
programs is made: the AI and Code room's list is the profiles of kind `ai`, the Media room's list is the profiles of
kind `media`.

## Where profiles live

- `AiClients\` beside `Roda.exe`: the profiles Roda ships (Claude Code, Claude, ChatGPT, Copilot, Gemini, Codex CLI,
  Gemini CLI, LM Studio, Ollama), and the programming tools of the Code room (Visual Studio Code, Cursor, Antigravity,
  Visual Studio, Git GUI, Zed, GitHub Desktop and the JetBrains programs). Nothing is sent to a programming tool and it
  reports no state, so it is not on Roda's AI page. The Media room's players and streaming sites are profiles of kind
  `media` in the same folder (`media-spotify.json`, `media-vlc.json`, `media-youtube.json`...; Roda's own start with `media-`, which is how RodaPE, with no AI kind, ships only them). They take nothing and report no state either.
- `<Roda folder>\Home\<account>\AiClients\` (`%LOCALAPPDATA%\Roda\AiClients\` for a Roda not installed in its folder):
  your own. A file there with the same `id` replaces the shipped one; a file with a new `id` adds a program. A file
  that cannot be read is skipped, with a line in Roda's log, and the others still work. Roda reads the folder again
  when a file in it changes. A file without `kind` is an AI profile.

To add a program to the Media room, put a file like this in your profiles folder (Settings, AI, Client profiles, Open
the profiles folder):

```json
{ "id": "media-my-player", "name": "My player", "kind": "media", "windows": { "programs": [ "myplayer.exe" ] }, "takes": "none" }
```

A window of `myplayer.exe` then goes to the Media screen when it opens, and the program is on the Media list.

## The format

```json
{
  "id": "claude-code",
  "name": "Claude Code",
  "kind": "ai",
  "windows": { "terminal": true, "programs": [], "appIds": [], "sites": [] },
  "takes": "path",
  "state": {
    "report": "hooks",
    "file": "~/.claude/settings.json",
    "format": "json",
    "lines": { "hooks": { "Stop": [ { "hooks": [ { "type": "command", "command": "\"{roda}\" --ai-state - done client=claude-code" } ] } ] } }
  }
}
```

| Field | Meaning |
|---|---|
| `id` | Lower-case letters, digits and dashes. Also the file's name (`claude-code.json`). |
| `name` | The name Roda shows. |
| `kind` | The feature desktop kind it belongs to: `ai` (also the Code room's tools) or `media`. The other kinds have no list of programs yet. |
| `windows.programs` | Program file names, without a folder (`claude.exe`). For a Tcl program the name of its script (`git-gui`), not `wish.exe`. |
| `windows.appIds` | App ids of Store apps or site apps. A package family name (`Claude_pzs8sxrjxfjjc`) matches every app in the package. |
| `windows.sites` | Web addresses a site app of the program opens (`chatgpt.com`). A window of that site installed as an app from Edge or Chrome, or made a web app in Roda, belongs to the program. A bare host is taken as the page `https://host/` the app was installed from. |
| `windows.terminal` | `true` for a tool that runs in a terminal. Its window is found from the state command, not from a program file. |
| `takes` | `picture` (pasted into the window), `path` (a file's path typed into the window, for terminal tools) or `none`. |
| `state.report` | `hooks`, `notify` (a program run when a turn ends: done only), `media` (playing or paused, from Windows' media controls; no settings file) or `none` (no state is shown). |
| `state.file` | The program's settings file that the lines go into. `~` is your user folder. |
| `state.format` | `json` (the lines are a JSON object merged into the file) or `toml` (the lines are text). |
| `state.lines` | What "Connect" adds to the settings file and "Disconnect" takes out. `{roda}` is the full path of `Roda.exe`, with forward slashes. |
| `state.note` | Optional. What each line does, for people reading the profile. |

## The state command

```
Roda.exe --ai-state <session> <state> [client=<id>] [name=<text>] [cwd=<folder>]
```

- `<state>` is `working`, `waiting`, `done` or `ended`. `ended` takes the session off the menu bar.
- `<session>` is any id for the session. Use `-` to read it from the hook's JSON: on standard input (`session_id`
  and `cwd`, as Claude Code and Gemini CLI send it) or as a JSON argument at the end (`thread-id` and `cwd`, as Codex
  CLI's notify adds it).
- `name` is shown on hover. Without it Roda shows the last part of `cwd`, the project folder's name.
- Write `--ai-state`, not `/ai-state`: Git Bash, which runs Claude Code's hooks on Windows, turns `/ai-state` into a
  file path.

The command finds the window the session runs in (the terminal or app that ran the hook) and passes the state to
Roda over a pipe that only this Windows user in this Windows session can open. It takes only state messages. It ends
at once, with exit code 0, when Roda is not running, so a hook never fails because of Roda. Exit code 1 means the
words were not a state message.

To see what Roda has received, with Developer tools on: `Roda.exe /ctl ai`.
