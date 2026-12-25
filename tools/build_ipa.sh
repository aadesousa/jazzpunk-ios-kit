#!/bin/bash
# On the Mac: Unity's Xcode project -> unsigned IPA.   usage: build_ipa.sh <XcodeProject folder> <new.ipa>
set -eu -o pipefail
[ $# = 2 ] || { echo "usage: $0 <XcodeProject folder> <new.ipa>"; exit 1; }
P=$(cd "$1" && pwd); mkdir -p "$(dirname "$2")"; OUT="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
[ -d "$P/Unity-iPhone.xcodeproj" ] || { echo "STOPPED: no Unity-iPhone.xcodeproj in $P"; exit 1; }
[ -e "$OUT" ] && { echo "STOPPED: $OUT exists already"; exit 1; }
command -v xcodebuild >/dev/null || { echo "STOPPED: Xcode is not installed, or not selected with xcode-select"; exit 1; }
v=$(xcodebuild -version); v=${v%%$'\n'*}; echo "$v"
case "$v" in "Xcode 26."*|"Xcode 26") ;; *) echo "STOPPED: Xcode 26 is needed. Apps made by this Unity with the iOS 27 SDK do not start."; exit 1;; esac
[ "$(df -g "$P" | awk 'NR==2{print $4}')" -ge 15 ] || { echo "STOPPED: less than 15 GB free"; exit 1; }
D=$(mktemp -d "${TMPDIR:-/tmp}/jazz-ipa.XXXXXX"); trap 'rm -rf "$D"' EXIT
# a project that came from Windows has lost its "may be run" marks
find "$P" -name "*.sh" -exec chmod +x {} +; chmod +x "$P"/usymtool* "$P"/process_symbols* 2>/dev/null || true
[ ! -d "$P/Il2CppOutputProject/IL2CPP/build" ] || find "$P/Il2CppOutputProject/IL2CPP/build" -type f -exec sh -c 'case "$(file -b "$1")" in Mach-O*) chmod +x "$1";; esac' _ {} \;
xattr -dr com.apple.quarantine "$P" 2>/dev/null || true
echo "building, 4 minutes on a fast Mac, up to 40 on a slow one; the log is $P/xcode.log"
xcodebuild -project "$P/Unity-iPhone.xcodeproj" -target Unity-iPhone -configuration Release -sdk iphoneos -arch arm64 -parallelizeTargets \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" DEVELOPMENT_TEAM="" DEBUG_INFORMATION_FORMAT=dwarf COMPILER_INDEX_STORE_ENABLE=NO \
  SYMROOT="$D/products" OBJROOT="$D/obj" build > "$P/xcode.log" 2>&1 || { grep -E "error:|FAILED" "$P/xcode.log" | head -20 || true; echo "STOPPED: the build failed, see $P/xcode.log"; exit 1; }
app=$(echo "$D"/products/Release-iphoneos/*.app); [ -d "$app" ] || { echo "STOPPED: the build made no app, see $P/xcode.log"; exit 1; }; rm -rf "$app/_CodeSignature" "$app/embedded.mobileprovision"
mkdir -p "$D/ipa/Payload"; ditto "$app" "$D/ipa/Payload/$(basename "$app")"; (cd "$D/ipa" && zip -qry -6 "$OUT" Payload)
ls -lh "$OUT"; shasum -a 256 "$OUT"; echo "DONE. This file contains the game: keep it to yourself."
