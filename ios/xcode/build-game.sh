#!/bin/bash
# Run by Xcode: builds the .NET app and puts it in the bundle, which Xcode then signs and installs.
set -euo pipefail

DOTNET="$HOME/.dotnet/dotnet"
[ -x "$DOTNET" ] || DOTNET="$(command -v dotnet || true)"
[ -n "$DOTNET" ] || { echo "error: The .NET 10 SDK was not found in ~/.dotnet"; exit 1; }

if [ "$PLATFORM_NAME" = "iphonesimulator" ]; then RID=iossimulator-arm64; else RID=ios-arm64; fi

OUT="$TARGET_TEMP_DIR/dotnet/"
APP="$OUT$PRODUCT_NAME.app"

# The .NET build doesn't notice changes of Info.plist
find "$SRCROOT/../obj" -name AppManifest.plist ! -newer "$SRCROOT/../Info.plist" -delete 2>/dev/null || true

# The machine code of the sound also depends on the trimmed system libraries, which change with the game.
# The .NET build only looks at the sound itself, and the app would end at the start
find "$SRCROOT/../obj" -path '*/aot-output/*' -name 'OpenCiv1.Audio*' -delete 2>/dev/null || true

# MSBuild reads environment variables as properties, so the ones from Xcode must not reach it
env -i HOME="$HOME" USER="$USER" TMPDIR="${TMPDIR:-/tmp}" LANG=en_US.UTF-8 \
	PATH="$(dirname "$DOTNET"):/usr/bin:/bin:/usr/sbin:/sbin" \
	DEVELOPER_DIR="$DEVELOPER_DIR" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 \
	"$DOTNET" build "$SRCROOT/../OpenCiv1.iOS.csproj" -c "$CONFIGURATION" -r "$RID" -m:4 -nodeReuse:false \
	-p:ApplicationId="$PRODUCT_BUNDLE_IDENTIFIER" -p:EnableCodeSigning=false -o "$OUT"

[ -f "$APP/$EXECUTABLE_NAME" ] || { echo "error: $APP has no program"; exit 1; }

rsync -a --delete --exclude embedded.mobileprovision --exclude _CodeSignature "$APP/" "$TARGET_BUILD_DIR/$WRAPPER_NAME/"

# Xcode signs only the app itself, the frameworks and libraries that came with the .NET build have to be signed before it.
# Only the simulator has loose libraries
if [ "${CODE_SIGNING_ALLOWED:-YES}" = "YES" ] && [ -n "${EXPANDED_CODE_SIGN_IDENTITY:-}" ]; then
	for FILE in "$TARGET_BUILD_DIR/$WRAPPER_NAME/Frameworks/"*.framework "$TARGET_BUILD_DIR/$WRAPPER_NAME/"*.dylib; do
		[ -e "$FILE" ] || continue
		/usr/bin/codesign --force --sign "$EXPANDED_CODE_SIGN_IDENTITY" --timestamp=none "$FILE"
	done
fi
