#!/usr/bin/env python3
"""Builds GameStudioKit-<version>.unitypackage for a GitHub release (Python 3, standard library only).

The .unitypackage installs the package under Assets/GameStudioKit/. Unity does not import folders whose
name ends with '~', so the parts the installer needs are renamed:

  Studio~/                  -> StudioSource/   (agents, skills, rules, hooks, library, seed, settings)
  Installer~/install-studio.sh -> Installer/install-studio.sh

Left out: Tests/, Documentation~/, Skills~/ (the package's own agent skill; install the package through the
Package Manager or copy Skills~/ from the repository to get it) and this script.

Files that already have a .meta in the repository keep it. Every other file and folder gets a generated
.meta whose GUID is derived from its path, so later builds update the same assets instead of adding copies.

Usage: python3 Installer~/build_unitypackage.py [output-folder]   (default: the current folder)
"""

import gzip
import hashlib
import io
import json
import os
import sys
import tarfile

PACKAGE_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TARGET_ROOT = "Assets/GameStudioKit"
GUID_SEED = "com.emreemiroglu.gamestudiokit/"
ROOT_FILES = ["package.json", "README.md", "CHANGELOG.md", "LICENSE.md", "ROADMAP.md"]
RENAMED = [("Studio~", "StudioSource"), ("Installer~/install-studio.sh", "Installer/install-studio.sh")]
COPIED_FOLDERS = ["Editor"]
TEXT_EXTENSIONS = {".md", ".json", ".txt", ".xml", ".yaml", ".yml", ".csv", ".html", ".htm", ".bytes"}
IGNORED_NAMES = {".DS_Store", "Thumbs.db"}
FIXED_MTIME = 1700000000

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""

FILE_META = """fileFormatVersion: 2
guid: {guid}
{importer}:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def generated_guid(target):
    return hashlib.md5((GUID_SEED + target).encode("utf-8")).hexdigest()


def read_guid(meta_text):
    for line in meta_text.splitlines():
        if line.startswith("guid:"):
            return line.split(":", 1)[1].strip()
    raise ValueError("meta without guid")


def generated_meta(target, is_folder):
    guid = generated_guid(target)
    if is_folder:
        return guid, FOLDER_META.format(guid=guid)
    importer = "TextScriptImporter" if os.path.splitext(target)[1].lower() in TEXT_EXTENSIONS else "DefaultImporter"
    return guid, FILE_META.format(guid=guid, importer=importer)


def walk_files(folder):
    for directory, folders, files in os.walk(folder):
        folders.sort()
        for name in sorted(files):
            if name not in IGNORED_NAMES and not name.endswith(".meta"):
                yield os.path.join(directory, name)


def collect():
    """(target path, source file or None for folders, meta text) for every asset, folders included."""
    entries = {}

    def add_file(source, target, keep_meta):
        meta_path = source + ".meta"
        if keep_meta and not os.path.isfile(meta_path):
            raise SystemExit("missing .meta for {} (a Package Manager install would ignore it)".format(source))
        if keep_meta:
            with open(meta_path, encoding="utf-8") as handle:
                meta = handle.read()
        else:
            meta = generated_meta(target, False)[1]
        entries[target] = (source, meta)

    for name in ROOT_FILES:
        add_file(os.path.join(PACKAGE_ROOT, name), TARGET_ROOT + "/" + name, True)

    for folder in COPIED_FOLDERS:
        base = os.path.join(PACKAGE_ROOT, folder)
        for source in walk_files(base):
            relative = os.path.relpath(source, PACKAGE_ROOT).replace(os.sep, "/")
            add_file(source, TARGET_ROOT + "/" + relative, True)

    for source_name, target_name in RENAMED:
        source = os.path.join(PACKAGE_ROOT, source_name)
        if os.path.isfile(source):
            add_file(source, TARGET_ROOT + "/" + target_name, False)
            continue
        for path in walk_files(source):
            relative = os.path.relpath(path, source).replace(os.sep, "/")
            add_file(path, TARGET_ROOT + "/" + target_name + "/" + relative, False)

    folders = set()
    for target in list(entries):
        parts = target.split("/")
        for depth in range(2, len(parts)):
            folders.add("/".join(parts[:depth]))

    for folder in folders:
        relative = folder[len(TARGET_ROOT) + 1:] if folder != TARGET_ROOT else ""
        meta_path = os.path.join(PACKAGE_ROOT, relative) + ".meta" if relative else None
        if meta_path and os.path.isfile(meta_path) and relative.split("/")[0] in COPIED_FOLDERS:
            with open(meta_path, encoding="utf-8") as handle:
                entries[folder] = (None, handle.read())
        else:
            entries[folder] = (None, generated_meta(folder, True)[1])

    return entries


def add_bytes(archive, name, data):
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mtime = FIXED_MTIME
    info.mode = 0o644
    archive.addfile(info, io.BytesIO(data))


def build(output_folder):
    with open(os.path.join(PACKAGE_ROOT, "package.json"), encoding="utf-8") as handle:
        version = json.load(handle)["version"]

    entries = collect()
    guids = {}
    for target, (_source, meta) in entries.items():
        guid = read_guid(meta)
        if guid in guids:
            raise SystemExit("duplicate guid {} for {} and {}".format(guid, guids[guid], target))
        guids[guid] = target

    output = os.path.join(output_folder, "GameStudioKit-{}.unitypackage".format(version))
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w", format=tarfile.GNU_FORMAT) as archive:
        for target in sorted(entries):
            source, meta = entries[target]
            guid = read_guid(meta)
            folder = tarfile.TarInfo(guid)
            folder.type = tarfile.DIRTYPE
            folder.mtime = FIXED_MTIME
            folder.mode = 0o755
            archive.addfile(folder)
            add_bytes(archive, guid + "/pathname", target.encode("utf-8"))
            add_bytes(archive, guid + "/asset.meta", meta.encode("utf-8"))
            if source is not None:
                with open(source, "rb") as handle:
                    add_bytes(archive, guid + "/asset", handle.read())

    with open(output, "wb") as handle:
        with gzip.GzipFile(filename="", mode="wb", fileobj=handle, mtime=FIXED_MTIME) as compressed:
            compressed.write(buffer.getvalue())

    files = sum(1 for source, _meta in entries.values() if source is not None)
    print("{} ({} files, {} folders)".format(output, files, len(entries) - files))


if __name__ == "__main__":
    build(sys.argv[1] if len(sys.argv) > 1 else os.getcwd())
