#!/bin/sh
# Store builds.
#   tools/release/build.sh android <build number> [version]   -> game/Builds/Pugnora.aab, signed with the key from make_keystore.sh
#   PUGNORA_TEAM=<Apple team id> tools/release/build.sh ios <build number> [version]
#        -> Unity export, Xcode archive, upload to App Store Connect (TestFlight). UPLOAD=0 keeps the .ipa on disk instead.
# The build number must go up with every upload. Version and build are stamped for the build only; the project file is put back.
set -e
root=$(cd "$(dirname "$0")/../.." && pwd); G="$root/game"; out="$G/Builds"
U=${UNITY:-/Applications/Unity/Hub/Editor/6000.4.11f1/Unity.app/Contents/MacOS/Unity}
what=$1; build=$2; version=${3:-1.0}
[ -n "$build" ] || { echo "usage: build.sh ios|android <build number> [version]"; exit 1; }
export PUGNORA_BUILD="$build" PUGNORA_VERSION="$version"
mkdir -p "$out"; log="$out/release-$what.log"; settings="$G/ProjectSettings/ProjectSettings.asset"
cp "$settings" "$out/.settings-before"
restore() { cp "$out/.settings-before" "$settings"; rm -f "$out/.settings-before"; }
trap restore EXIT

case "$what" in
android)
  "$U" -batchmode -nographics -quit -projectPath "$G" -buildTarget Android -executeMethod BuildScript.AndroidBundle -logFile "$log" || { grep -E "^BUILD |error CS" "$log" | head; exit 1; }
  grep -E "^BUILD " "$log"; ls -la "$out/Pugnora.aab" ;;
ios)
  : "${PUGNORA_TEAM:?set PUGNORA_TEAM to the Apple team id}"
  "$U" -batchmode -nographics -quit -projectPath "$G" -buildTarget iOS -executeMethod BuildScript.IOSStore -logFile "$log" || { grep -E "^BUILD |error CS" "$log" | head; exit 1; }
  grep -E "^BUILD " "$log"
  restore; trap - EXIT
  arch="$out/Pugnora.xcarchive"; rm -rf "$arch" "$out/iOS-export"
  xcodebuild -project "$out/iOS-Store/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration Release -sdk iphoneos \
    -destination "generic/platform=iOS" -archivePath "$arch" -derivedDataPath "$out/iOS-Store-dd" \
    -allowProvisioningUpdates DEVELOPMENT_TEAM="$PUGNORA_TEAM" CODE_SIGN_STYLE=Automatic archive -quiet > "$out/release-ios-archive.log" 2>&1 \
    || { grep -E "error:" "$out/release-ios-archive.log" | head; exit 1; }
  dest=upload; [ "$UPLOAD" = "0" ] && dest=export
  cat > "$out/ExportOptions.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>method</key><string>app-store-connect</string>
  <key>destination</key><string>$dest</string>
  <key>teamID</key><string>$PUGNORA_TEAM</string>
  <key>signingStyle</key><string>automatic</string>
  <key>manageAppVersionAndBuildNumber</key><false/>
  <key>uploadSymbols</key><true/>
</dict></plist>
PLIST
  xcodebuild -exportArchive -archivePath "$arch" -exportOptionsPlist "$out/ExportOptions.plist" -exportPath "$out/iOS-export" \
    -allowProvisioningUpdates > "$out/release-ios-export.log" 2>&1 || { grep -E "error:|Error" "$out/release-ios-export.log" | head; exit 1; }
  grep -E "EXPORT SUCCEEDED|Upload succeeded|uploaded" "$out/release-ios-export.log" | head -3; ls "$out/iOS-export" 2>/dev/null || true ;;   # an upload leaves no folder behind, and that is not a failure
*) echo "usage: build.sh ios|android <build number> [version]"; exit 1 ;;
esac
