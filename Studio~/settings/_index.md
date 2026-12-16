# settings/ (package-internal)

`hooks.json` is not copied as a file. The installer merges its `hooks` into the repository's
`.claude/settings.json`: entries whose command contains `gamestudiokit/studio_hooks.py` belong to
GameStudioKit and are replaced on every install; everything else in the file is left as it is. With
"Register hooks" off, the installer removes only its own entries. The optional `"agent": "producer"`
key is added only when the "producer as default agent" option is on and no `agent` is set, and is
removed only if the installer added it (recorded as `# default-agent:` in the install manifest).
