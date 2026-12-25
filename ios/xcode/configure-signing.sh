#!/bin/bash
# Sets the team that signs the app, and the identifier of the app.
# Usage: configure-signing.sh TEAMID [bundle.identifier]
set -euo pipefail
cd "$(dirname "$0")"
TEAM=${1:-}
[[ "$TEAM" =~ ^[A-Z0-9]{10}$ ]] || { echo "Usage: $0 TEAMID [bundle.identifier]   The Team ID has 10 capital letters and digits"; exit 1; }
BUNDLE=${2:-local.openciv1.$(echo "$TEAM" | tr '[:upper:]' '[:lower:]')}
[[ "$BUNDLE" =~ ^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$ ]] || { echo "An identifier looks like com.yourname.openciv1"; exit 1; }
sed -i '' -E "s/DEVELOPMENT_TEAM = [^;]*;/DEVELOPMENT_TEAM = $TEAM;/g; s/PRODUCT_BUNDLE_IDENTIFIER = [^;]*;/PRODUCT_BUNDLE_IDENTIFIER = \"$BUNDLE\";/g" OpenCiv1.xcodeproj/project.pbxproj
echo "Team $TEAM, identifier $BUNDLE"
