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
#   --dry-run                        Print the plan, change nothing
#   --sync-package-skills <project>  Also copy every package's Skills~/<skill> from the Unity project's
#                                    Library/PackageCache and Packages folders into .claude/skills
#   -h, --help                       Show this help
#
# Works with bash 3.2+ (macOS), Git Bash (Windows) and Linux. Needs sha256sum or shasum.
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
package_root="$(dirname "$script_dir")"
source_root="$package_root/Studio~"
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

usage() { sed -n '2,18p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; }

while [ $# -gt 0 ]; do
  case "$1" in
    --repo) repo="$2"; shift 2 ;;
    --no-agents-mirror) mirror=0; shift ;;
    --overwrite) overwrite=1; shift ;;
    --dry-run) dry_run=1; shift ;;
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
  { echo "# GameStudioKit $version"; awk '{ i = index($0, "  "); print substr($0, i + 2) "\t" $0 }' "$new_manifest" | LC_ALL=C sort | cut -f 2-; } > "$repo/$manifest_rel"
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
[ "$dry_run" -eq 0 ] && echo "Next: open Claude Code in $repo and run /studio-start to fill in the Head of Studio profile."
exit 0
