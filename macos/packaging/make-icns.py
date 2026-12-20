#!/usr/bin/env python3
"""Build a minimal, valid macOS .icns icon from a 256x256 PNG (ic08 PNG chunk)."""
import struct
import sys
from pathlib import Path

if len(sys.argv) != 3:
    print("Usage: make-icns.py <input-256.png> <output.icns>", file=sys.stderr)
    sys.exit(2)

png = Path(sys.argv[1]).read_bytes()
chunk = b"ic08" + struct.pack(">I", len(png) + 8) + png
icns = b"icns" + struct.pack(">I", len(chunk) + 8) + chunk
out = Path(sys.argv[2])
out.parent.mkdir(parents=True, exist_ok=True)
out.write_bytes(icns)
print(f"Wrote {out} ({len(icns)} bytes)")
