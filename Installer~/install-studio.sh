#!/usr/bin/env bash
# GameStudioKit studio installer for when the Unity Editor is not open.
# Same behaviour and same install manifest as Tools > GameStudioKit > Studio Setup.
#
# Usage (from anywhere inside the repository):
#   bash <package>/Installer~/install-studio.sh [options]
#
# Options:
#   --repo <dir>                     Repository root (default: nearest folder above the current one with .git)
#   --no-agents-mirror               Do not install .agents/skills and the AGENTS.md block
#   --overwrite                      Replace managed files you modified or deleted
#   --no-hooks                       Do not register the studio hooks in .claude/settings.json (removes ours)
#   --default-agent                  Set "agent": "producer" in .claude/settings.json (removed again when
#                                    omitted, only if GameStudioKit set it)
#   --dry-run                        Print the plan, change nothing
#   --sync-package-skills <project>  Also copy every package's Skills~/<skill> from the Unity project's
#                                    Library/PackageCache and Packages folders into .claude/skills
#   -h, --help                       Show this help
#
# Works with bash 3.2+ (macOS), Git Bash (Windows) and Linux. Needs sha256sum or shasum; merging
# .claude/settings.json needs Python 3 (as do the hooks themselves), otherwise that step is skipped.
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
package_root="$(dirname "$script_dir")"
source_root="$package_root/Studio~"
# The .unitypackage build installs under Assets/ with the folder renamed (Unity skips folders ending with '~').
[ -d "$source_root" ] || source_root="$package_root/StudioSource"
version="$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$package_root/package.json" | head -n 1)"

begin_prefix='<!-- GameStudioKit:begin'
begin_marker='<!-- GameStudioKit:begin (managed by the GameStudioKit installer; edit outside these markers) -->'
end_marker='<!-- GameStudioKit:end -->'
manifest_rel='.claude/gamestudiokit/install-manifest.txt'
skills_record_rel='.claude/gamestudiokit/package-skills.txt'

repo=""
mirror=1
overwrite=0
dry_run=0
sync_project=""
hooks=1
default_agent=0

usage() { sed -n '2,22p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; }

while [ $# -gt 0 ]; do
  case "$1" in
    --repo) repo="$2"; shift 2 ;;
    --no-agents-mirror) mirror=0; shift ;;
    --overwrite) overwrite=1; shift ;;
    --dry-run) dry_run=1; shift ;;
    --no-hooks) hooks=0; shift ;;
    --default-agent) default_agent=1; shift ;;
    --sync-package-skills) sync_project="$2"; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Unknown option: $1" >&2; usage >&2; exit 2 ;;
  esac
done

if [ ! -d "$source_root" ]; then
  echo "Studio source folder not found: $source_root" >&2
  exit 1
fi

if [ -z "$repo" ]; then
  dir="$(pwd)"
  repo="$dir"
  while [ "$dir" != "/" ]; do
    if [ -e "$dir/.git" ]; then repo="$dir"; break; fi
    dir="$(dirname "$dir")"
  done
fi
repo="$(cd "$repo" && pwd)"

if command -v sha256sum >/dev/null 2>&1; then
  hash_file() { sha256sum "$1" | cut -d ' ' -f 1; }
elif command -v shasum >/dev/null 2>&1; then
  hash_file() { shasum -a 256 "$1" | cut -d ' ' -f 1; }
else
  echo "sha256sum or shasum is required." >&2
  exit 1
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
old_manifest="$work/old-manifest"
new_manifest="$work/new-manifest"
shipped="$work/shipped"
: > "$new_manifest"; : > "$shipped"
if [ -f "$repo/$manifest_rel" ]; then grep -v '^#' "$repo/$manifest_rel" > "$old_manifest" || true; else : > "$old_manifest"; fi
agent_before=0
if [ -f "$repo/$manifest_rel" ] && grep -q '^# default-agent: ' "$repo/$manifest_rel"; then agent_before=1; fi
agent_after=$agent_before

recorded_hash() {
  awk -v p="$1" '{ i = index($0, "  "); if (i > 0 && substr($0, i + 2) == p) { print substr($0, 1, i - 1); exit } }' "$old_manifest"
}

report() { # kind target [reason]
  if [ -n "${3:-}" ]; then printf '%-9s %s (%s)\n' "$1" "$2" "$3"; else printf '%-9s %s\n' "$1" "$2"; fi
}

copy_file() { # source target-relative
  [ "$dry_run" -eq 1 ] && return 0
  mkdir -p "$(dirname "$repo/$2")"
  cp "$1" "$repo/$2"
}

list_files() { # folder
  [ -d "$1" ] || return 0
  (cd "$1" && find . -type f ! -name '_*' ! -name '*.meta' ! -name '.DS_Store' ! -name 'Thumbs.db' | sed 's|^\./||' | LC_ALL=C sort)
}

join_path() { if [ -z "$1" ]; then printf '%s' "$2"; else printf '%s/%s' "${1%/}" "$2"; fi; }

install_managed() { # source-folder target-folder
  list_files "$source_root/$1" | while IFS= read -r rel; do
    src="$source_root/$1/$rel"
    target="$(join_path "$2" "$rel")"
    echo "$target" >> "$shipped"
    src_hash="$(hash_file "$src")"
    rec="$(recorded_hash "$target")"
    if [ ! -f "$repo/$target" ]; then
      if [ -n "$rec" ] && [ "$overwrite" -eq 0 ]; then
        echo "$rec  $target" >> "$new_manifest"; report Skip "$target" "deleted by you, not restored"
      else
        copy_file "$src" "$target"; echo "$src_hash  $target" >> "$new_manifest"; report Create "$target"
      fi
      continue
    fi
    disk_hash="$(hash_file "$repo/$target")"
    if [ "$disk_hash" = "$src_hash" ]; then
      echo "$src_hash  $target" >> "$new_manifest"
    elif [ -n "$rec" ] && [ "$disk_hash" = "$rec" ]; then
      copy_file "$src" "$target"; echo "$src_hash  $target" >> "$new_manifest"; report Update "$target"
    elif [ "$overwrite" -eq 1 ]; then
      copy_file "$src" "$target"; echo "$src_hash  $target" >> "$new_manifest"; report Overwrite "$target" "your changes are replaced"
    elif [ -z "$rec" ]; then
      report Skip "$target" "a file with this name already exists and was not installed by GameStudioKit, kept"
    else
      echo "$rec  $target" >> "$new_manifest"; report Skip "$target" "modified by you, kept"
    fi
  done
}

install_seed() { # source-folder
  list_files "$source_root/$1" | while IFS= read -r rel; do
    if [ ! -f "$repo/$rel" ]; then
      copy_file "$source_root/$1/$rel" "$rel"; report Create "$rel"
    fi
  done
}

install_block() { # block-source target-relative
  [ -f "$source_root/$1" ] || return 0
  body="$work/body"; merged="$work/merged"
  # Body: CRLF to LF, surrounding blank lines removed (matches ManagedBlock.Merge's Trim()).
  tr -d '\r' < "$source_root/$1" | awk '{ lines[NR] = $0 } END { s = 1; e = NR;
    while (s <= e && lines[s] ~ /^[[:space:]]*$/) s++; while (e >= s && lines[e] ~ /^[[:space:]]*$/) e--;
    for (i = s; i <= e; i++) print lines[i] }' > "$body"
  { echo "$begin_marker"; cat "$body"; echo "$end_marker"; } > "$work/block"
  target="$repo/$2"
  if [ ! -f "$target" ] || [ -z "$(tr -d '[:space:]' < "$target")" ]; then
    cp "$work/block" "$merged"
  elif grep -qF "$begin_prefix" "$target" && grep -qF "$end_marker" "$target"; then
    tr -d '\r' < "$target" | awk -v bp="$begin_prefix" -v em="$end_marker" -v bf="$work/block" '
      inside == 0 && index($0, bp) == 1 { while ((getline l < bf) > 0) print l; inside = 1; next }
      inside == 1 { if (index($0, em) > 0) inside = 2; next }
      { print }' > "$merged"
  else
    { tr -d '\r' < "$target" | awk '{ lines[NR] = $0 } END { e = NR; while (e >= 1 && lines[e] ~ /^[[:space:]]*$/) e--;
        for (i = 1; i <= e; i++) print lines[i] }'; echo; cat "$work/block"; } > "$merged"
  fi
  if [ ! -f "$target" ]; then
    report Create "$2"
  elif cmp -s "$merged" "$target"; then
    return 0
  else
    report Update "$2"
  fi
  if [ "$dry_run" -eq 0 ]; then mkdir -p "$(dirname "$target")"; cp "$merged" "$target"; fi
}

# Same rules as SettingsMerge.cs: GameStudioKit's hook handlers (command contains the marker) are replaced,
# everything else is kept; output matches SimpleJson.Serialize byte for byte.
cat > "$work/merge_settings.py" <<'PY'
import json, os, sys

MARKER = "gamestudiokit/studio_hooks.py"

class Raw(str):
    pass

def reject(name):
    raise ValueError("invalid constant " + name)

def load(path):
    with open(path, encoding="utf-8-sig") as handle:
        return json.loads(handle.read(), object_pairs_hook=dict, parse_float=Raw, parse_int=Raw, parse_constant=reject)

def text(value):
    out = ['"']
    for ch in value:
        if ch == '"': out.append('\\"')
        elif ch == '\\': out.append('\\\\')
        elif ch == '\n': out.append('\\n')
        elif ch == '\r': out.append('\\r')
        elif ch == '\t': out.append('\\t')
        elif ch == '\b': out.append('\\b')
        elif ch == '\f': out.append('\\f')
        elif ord(ch) < 0x20: out.append('\\u%04x' % ord(ch))
        else: out.append(ch)
    out.append('"')
    return "".join(out)

def dump(value, depth=0):
    pad, inner = "  " * depth, "  " * (depth + 1)
    if value is None: return "null"
    if value is True: return "true"
    if value is False: return "false"
    if isinstance(value, Raw): return str(value)
    if isinstance(value, str): return text(value)
    if isinstance(value, dict):
        if not value: return "{}"
        return "{\n" + ",\n".join(inner + text(k) + ": " + dump(v, depth + 1) for k, v in value.items()) + "\n" + pad + "}"
    if isinstance(value, list):
        if not value: return "[]"
        return "[\n" + ",\n".join(inner + dump(v, depth + 1) for v in value) + "\n" + pad + "]"
    if isinstance(value, int): return str(value)
    raise ValueError("unsupported value")

def own(handler):
    return isinstance(handler, dict) and isinstance(handler.get("command"), str) and MARKER in handler["command"]

def main():
    target, spec_path, hooks_on, agent_on, agent_before, out = sys.argv[1:7]
    if sys.version_info[0] < 3:
        print("skip|python 3 required"); return
    try:
        exists = os.path.isfile(target)
        settings = load(target) if exists else {}
        if not isinstance(settings, dict): raise ValueError(".claude/settings.json is not a JSON object")
        before = dump(settings) + "\n" if exists else None
        hooks = settings.get("hooks")
        if isinstance(hooks, dict):
            removed_any = False
            for event in list(hooks.keys()):
                groups = hooks[event]
                if not isinstance(groups, list): continue
                removed_here = False
                for index in range(len(groups) - 1, -1, -1):
                    group = groups[index]
                    if not isinstance(group, dict) or not isinstance(group.get("hooks"), list): continue
                    kept = [h for h in group["hooks"] if not own(h)]
                    if len(kept) == len(group["hooks"]): continue
                    removed_here = True
                    group["hooks"] = kept
                    if not kept: del groups[index]
                if removed_here and not groups: del hooks[event]
                removed_any = removed_any or removed_here
            if removed_any and not hooks: del settings["hooks"]
        if hooks_on == "1" and os.path.isfile(spec_path):
            spec = load(spec_path)
            if not isinstance(spec, dict): raise ValueError("settings/hooks.json is not a JSON object")
            spec_hooks = spec.get("hooks")
            if isinstance(spec_hooks, dict) and spec_hooks:
                hooks = settings.get("hooks")
                if hooks is None:
                    hooks = {}; settings["hooks"] = hooks
                elif not isinstance(hooks, dict): raise ValueError('"hooks" is not an object')
                for event, groups in spec_hooks.items():
                    if not isinstance(groups, list): continue
                    current = hooks.get(event)
                    if current is None:
                        current = []; hooks[event] = current
                    elif not isinstance(current, list): raise ValueError("hooks.%s is not an array" % event)
                    current.extend(groups)
        note = ""
        has_agent = "agent" in settings
        ours = has_agent and settings["agent"] == "producer"
        agent_after = "0"
        if agent_on == "1":
            if not has_agent:
                settings["agent"] = "producer"; agent_after = "1"
            elif ours:
                agent_after = agent_before
            else:
                value = settings["agent"]
                note = '"agent" is already set to %s; kept, producer not made the default' % (
                    '"%s"' % value if isinstance(value, str) else "a non-string value")
        elif agent_before == "1" and ours:
            del settings["agent"]
        after = dump(settings) + "\n"
        changed = (bool(settings) if before is None else after != before)
        kind = "Unchanged" if not changed else ("Create" if before is None else "Update")
        if changed:
            with open(out, "w", encoding="utf-8", newline="") as handle: handle.write(after)
        print("%s|%s|%s" % (kind, agent_after, note))
    except (ValueError, OSError) as error:
        print("invalid|" + str(error).replace("|", "/").replace("\n", " "))

main()
PY

install_settings() {
  local target=".claude/settings.json" py="" result kind note
  py="$(command -v python3 || command -v python || true)"
  if [ -z "$py" ]; then
    report Skip "$target" "Python 3 not found; hooks not registered (the hooks need Python 3 too)"; return 0
  fi
  if ! result="$("$py" "$work/merge_settings.py" "$repo/$target" "$source_root/settings/hooks.json" "$hooks" "$default_agent" "$agent_before" "$work/settings.json" 2>/dev/null)"; then
    report Skip "$target" "Python 3 could not run; hooks not registered"; return 0
  fi
  kind="${result%%|*}"; result="${result#*|}"
  case "$kind" in
    skip) report Skip "$target" "$result"; return 0 ;;
    invalid) report Skip "$target" "not valid JSON, hooks not registered — fix the file and install again ($result)"; return 0 ;;
  esac
  agent_after="${result%%|*}"; note="${result#*|}"
  [ "$kind" = "Unchanged" ] && return 0
  report "$kind" "$target" "$note"
  if [ "$dry_run" -eq 0 ]; then mkdir -p "$repo/.claude"; cp "$work/settings.json" "$repo/$target"; fi
}

echo "GameStudioKit $version -> $repo$([ "$dry_run" -eq 1 ] && echo ' (dry run)')"

install_managed agents .claude/agents
install_managed skills .claude/skills
[ "$mirror" -eq 1 ] && install_managed skills .agents/skills
install_managed rules .claude/rules
install_managed hooks .claude/hooks
install_managed library .claude/gamestudiokit
install_seed seed
install_block blocks/CLAUDE.md CLAUDE.md
[ "$mirror" -eq 1 ] && install_block blocks/AGENTS.md AGENTS.md
install_settings

# Files installed earlier that the package no longer ships.
while IFS= read -r line; do
  [ -n "$line" ] || continue
  rec="${line%%  *}"; target="${line#*  }"
  grep -qxF "$target" "$shipped" && continue
  [ -f "$repo/$target" ] || continue
  if [ "$(hash_file "$repo/$target")" = "$rec" ]; then
    [ "$dry_run" -eq 0 ] && rm -f "$repo/$target"
    report Delete "$target" "no longer shipped"
  else
    report Skip "$target" "no longer shipped, kept because you modified it"
  fi
done < "$old_manifest"

if [ "$dry_run" -eq 0 ]; then
  mkdir -p "$(dirname "$repo/$manifest_rel")"
  { echo "# GameStudioKit $version"; [ "$agent_after" = "1" ] && echo "# default-agent: producer"; awk '{ i = index($0, "  "); print substr($0, i + 2) "\t" $0 }' "$new_manifest" | LC_ALL=C sort | cut -f 2-; } > "$repo/$manifest_rel"
fi

if [ -n "$sync_project" ]; then
  record="$repo/$skills_record_rel"
  previous="$work/previous-skills"; synced="$work/synced-skills"
  if [ -f "$record" ]; then cp "$record" "$previous"; else : > "$previous"; fi
  : > "$synced"
  targets=".claude/skills"; [ "$mirror" -eq 1 ] && targets=".claude/skills .agents/skills"
  for skill in "$sync_project"/Library/PackageCache/*/Skills~/*/ "$sync_project"/Packages/*/Skills~/*/; do
    [ -f "$skill/SKILL.md" ] || continue
    name="$(basename "$skill")"
    if grep -qxF "$name" "$synced"; then echo "skipped $name: another package already ships a skill with this name"; continue; fi
    owned=0
    for t in $targets; do
      if [ -d "$repo/$t/$name" ] && ! grep -qxF "$name" "$previous"; then owned=1; fi
    done
    if [ "$owned" -eq 1 ]; then echo "skipped $name: a skill folder with this name exists and was not synced by GameStudioKit"; continue; fi
    if [ "$dry_run" -eq 0 ]; then
      for t in $targets; do
        rm -rf "${repo:?}/$t/$name"; mkdir -p "$repo/$t"; cp -R "$skill" "$repo/$t/$name"
        find "$repo/$t/$name" -name '*.meta' -type f -delete
      done
    fi
    echo "$name" >> "$synced"; echo "synced $name"
  done
  if [ "$dry_run" -eq 0 ]; then
    while IFS= read -r name; do [ -n "$name" ] && [ -d "$repo/.claude/skills/$name" ] && echo "$name" >> "$synced"; done < "$previous"
    mkdir -p "$(dirname "$record")"; LC_ALL=C sort -u "$synced" > "$record"
  fi
fi

echo "Done."
[ "$dry_run" -eq 0 ] && echo "Next: in $repo start the studio with $([ "$agent_after" = "1" ] && echo "'claude'" || echo "'claude --agent producer'") and run /studio-start."
exit 0
