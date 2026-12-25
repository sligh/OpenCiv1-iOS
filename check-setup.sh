#!/bin/bash
# Checks if the app can be built on this Mac, and optionally if the game files are complete. Changes nothing.
# Usage: ./check-setup.sh [folder with the files of the original game]
cd "$(dirname "$0")" || exit 1
PROBLEMS=0
ok() { echo "ok       $1"; }
missing() { echo "missing  $1"; PROBLEMS=$((PROBLEMS + 1)); }
warning() { echo "warning  $1"; }

if [ "$(uname -s)" = Darwin ] && [ "$(sysctl -n hw.optional.arm64 2>/dev/null)" = 1 ]; then
	ok "Mac with Apple silicon, macOS $(sw_vers -productVersion)"
else
	missing "A Mac with Apple silicon is needed"
fi

XCODE=$(xcodebuild -version 2>/dev/null | awk '/^Xcode/ { print $2 }')
if [ -z "$XCODE" ]; then
	missing "Xcode: install it from the App Store and open it once. If it's already there: sudo xcode-select -s /Applications/Xcode.app"
else
	ok "Xcode $XCODE"
	xcodebuild -checkFirstLaunchStatus >/dev/null 2>&1 || missing "Xcode isn't set up yet: open it once, or run: sudo xcodebuild -runFirstLaunch"
	xcodebuild -showsdks 2>/dev/null | grep -q iphoneos || missing "The iOS platform: xcodebuild -downloadPlatform iOS"
fi

DOTNET="$HOME/.dotnet/dotnet"
[ -x "$DOTNET" ] || DOTNET=$(command -v dotnet)
if [ -z "$DOTNET" ]; then
	missing ".NET 10 SDK: curl -sSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh && bash dotnet-install.sh --channel 10.0"
elif ! "$DOTNET" --list-sdks | grep -q '^10\.'; then
	missing ".NET 10 SDK, $DOTNET only has: $("$DOTNET" --list-sdks | awk '{ print $1 }' | tr '\n' ' ')"
else
	ok ".NET SDK $("$DOTNET" --list-sdks | awk '/^10\./ { print $1 }' | tail -1)"
	WORKLOAD=$("$DOTNET" workload list 2>/dev/null | awk '$1 == "ios" { print $2 }')
	if [ -z "$WORKLOAD" ]; then
		missing "The iOS workload: $DOTNET workload install ios"
	else
		ok "iOS workload $WORKLOAD"
		# 27.3.10074/10.0.100 is for Xcode 27.3
		NEEDED=$(echo "$WORKLOAD" | cut -d. -f1,2)
		[ -z "$XCODE" ] || [ "$(echo "$XCODE" | cut -d. -f1,2)" = "$NEEDED" ] ||
			warning "The workload was made for Xcode $NEEDED, this is $XCODE. If the build complains: $DOTNET workload update, or install that Xcode"
	fi
fi

FREE=$(df -g . | awk 'NR == 2 { print $4 }')
[ "$FREE" -ge 10 ] || warning "Only $FREE GB are free, the build needs about 10"

if grep -q 'DEVELOPMENT_TEAM = "";' ios/xcode/OpenCiv1.xcodeproj/project.pbxproj; then
	warning "No signing team yet. It's only needed for a real device, see step 3 of the instructions"
fi

if [ -n "$1" ]; then
	if [ ! -d "$1" ]; then
		missing "The folder $1 doesn't exist"
	else
		FOUND=$(find "$1" -type f | sed 's,.*/,,' | tr '[:upper:]' '[:lower:]' | sort -u)
		NEEDED=$(sed -n '/RequiredResourceFiles = /,/};/p' src/Game/OpenCivOneGame.cs | grep -oE '"[a-z0-9]+\.[a-z]+"' | tr -d '"' | sort -u)
		ABSENT=$(comm -13 <(echo "$FOUND") <(echo "$NEEDED") | tr '\n' ' ')
		if [ -z "$ABSENT" ]; then ok "All $(echo "$NEEDED" | wc -l | tr -d ' ') game files"; else missing "Game files: $ABSENT"; fi
		echo "$FOUND" | grep -qx asound.cvl || warning "ASOUND.CVL isn't there, the game will be silent"
	fi
fi

echo
if [ $PROBLEMS = 0 ]; then echo "Ready to build."; else echo "$PROBLEMS to fix."; exit 1; fi
