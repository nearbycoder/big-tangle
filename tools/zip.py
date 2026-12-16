#!/usr/bin/env python3
"""Zips one folder: tools/zip.py <folder> <file.zip>. Keeps the links and the right to run that a Mac app needs, and leaves the owner and the clock out."""
import os
import stat
import sys
import zipfile

folder, target = sys.argv[1].rstrip("/"), sys.argv[2]
base = os.path.dirname(os.path.abspath(folder))
with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for at, folders, files in os.walk(os.path.abspath(folder)):
        folders.sort()
        for name in sorted(files) + [f for f in folders if os.path.islink(os.path.join(at, f))]:
            path = os.path.join(at, name)
            info = zipfile.ZipInfo(os.path.relpath(path, base), (2026, 1, 1, 0, 0, 0))
            info.create_system = 3  # Unix, so that the next line counts
            info.compress_type = zipfile.ZIP_DEFLATED
            if os.path.islink(path):
                info.external_attr = (stat.S_IFLNK | 0o755) << 16
                z.writestr(info, os.readlink(path))
            else:
                info.external_attr = (stat.S_IFREG | (0o755 if os.access(path, os.X_OK) else 0o644)) << 16
                with open(path, "rb") as f, z.open(info, "w", force_zip64=True) as to:
                    while part := f.read(1 << 20):
                        to.write(part)
