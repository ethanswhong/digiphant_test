#!/bin/sh
set -eu
source_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
bundle=$1
mkdir -p "$(dirname "$bundle")"
if [ -x "$bundle/Contents/MacOS/DigiPhantCamera" ] &&
   [ "$bundle" -nt "$source_dir/Camera.m" ] &&
   [ "$bundle" -nt "$source_dir/Info.plist" ] &&
   [ "$bundle" -nt "$source_dir/Camera.entitlements" ] &&
   [ "$bundle" -nt "$source_dir/build-macos.sh" ] &&
   /usr/bin/codesign --verify "$bundle"; then
    exit 0
fi

build_dir=$(mktemp -d "$(dirname "$bundle")/build.XXXXXXXX")
trap 'rm -rf "$build_dir"' EXIT
staged="$build_dir/DigiPhant Camera.app"
mkdir -p "$staged/Contents/MacOS"
cp "$source_dir/Info.plist" "$staged/Contents/Info.plist"
/usr/bin/xcrun clang -fobjc-arc -fblocks -Wno-deprecated-declarations \
    -framework AppKit -framework AVFoundation \
    "$source_dir/Camera.m" -o "$staged/Contents/MacOS/DigiPhantCamera"
/usr/bin/codesign --force --sign - --options runtime \
    --entitlements "$source_dir/Camera.entitlements" "$staged"
/usr/bin/codesign --verify --strict "$staged"
if [ -d "$bundle" ]; then mv "$bundle" "$build_dir/previous.app"; fi
mv "$staged" "$bundle"
touch "$bundle"
