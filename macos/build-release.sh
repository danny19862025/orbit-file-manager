#!/usr/bin/env bash
# Builds the macOS release: dist/Orbit-<version>-<rid>.zip (containing Orbit.app, self-contained) + .sha256.
# On macOS (Darwin), also ad-hoc signs Orbit.app and builds a drag-to-Applications .dmg.
#   macos/build-release.sh [osx-arm64|osx-x64]
set -euo pipefail
rid=${1:-osx-arm64}
case "$rid" in osx-arm64|osx-x64) ;; *) echo "Runtime must be osx-arm64 or osx-x64." >&2; exit 2;; esac
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/.." && pwd)
dotnet=${DOTNET:-dotnet}
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$here/Orbit.macOS.csproj" | head -1)
name="Orbit-$version-${rid}"
stage="$root/dist/$name"
app="$stage/Orbit.app"
rm -rf "$stage" "$root/dist/$name.zip" "$root/dist/$name.dmg"

"$dotnet" publish "$here/Orbit.macOS.csproj" -c Release -r "$rid" --self-contained true -o "$app/Contents/MacOS" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
  -p:DebugType=None -p:DebugSymbols=false
rm -f "$app/Contents/MacOS"/*.pdb

mkdir -p "$app/Contents/Resources" "$app/Contents/Resources/licences"
sed "s/{{VERSION}}/$version/g" "$here/packaging/Info.plist" > "$app/Contents/Info.plist"
if [ -f "$here/Assets/Orbit.icns" ]; then
  cp "$here/Assets/Orbit.icns" "$app/Contents/Resources/Orbit.icns"
else
  python3 "$here/packaging/make-icns.py" "$root/Assets/orbit-256.png" "$app/Contents/Resources/Orbit.icns"
fi
cp "$root/linux/Assets/Fonts/FluentSystemIcons-LICENSE.txt" "$app/Contents/Resources/licences/"
chmod 755 "$app/Contents/MacOS/orbit"

if [ "$(uname -s)" = "Darwin" ]; then
  codesign --force --deep --sign - "$app" || true
  # Create a clean drag-to-Applications DMG on macOS
  dmg_stage="$root/dist/${name}-dmg"
  rm -rf "$dmg_stage"
  mkdir -p "$dmg_stage"
  cp -R "$app" "$dmg_stage/Orbit.app"
  ln -s /Applications "$dmg_stage/Applications"
  hdiutil create -volname "Orbit $version" -srcfolder "$dmg_stage" -ov -format UDZO "$root/dist/$name.dmg"
  rm -rf "$dmg_stage"
  (cd "$root/dist" && shasum -a 256 "$name.dmg" > "$name.dmg.sha256")
  echo "Built dist/$name.dmg"
fi

if command -v zip >/dev/null 2>&1; then
  (cd "$stage" && zip -qry "$root/dist/$name.zip" "Orbit.app")
else
  python3 - "$stage" "$root/dist/$name.zip" <<'PY'
import os, sys, zipfile
stage, out_zip = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(out_zip, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
    for root, dirs, files in os.walk(os.path.join(stage, "Orbit.app")):
        for f in files:
            full = os.path.join(root, f)
            rel = os.path.relpath(full, stage)
            st = os.lstat(full)
            zi = zipfile.ZipInfo(rel)
            zi.external_attr = (st.st_mode & 0xFFFF) << 16
            with open(full, "rb") as fp:
                zf.writestr(zi, fp.read(), compress_type=zipfile.ZIP_DEFLATED)
PY
fi
if command -v sha256sum >/dev/null 2>&1; then
  (cd "$root/dist" && sha256sum "$name.zip" > "$name.zip.sha256")
else
  (cd "$root/dist" && shasum -a 256 "$name.zip" > "$name.zip.sha256")
fi
echo "Built dist/$name.zip"
