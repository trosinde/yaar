#!/bin/sh
# Writes the Compose file of a release (change publish-web-image, D3): deploy/web/docker-compose.release.yml with the image
# of the release in place of @IMAGE@, e.g. ghcr.io/trosinde/yaar-web:0.1.0-rc11@sha256:<digest>.
# Usage: sh build/web-compose.sh <image> <output>
set -eu
if [ "$#" -ne 2 ]; then
  echo "Usage: sh build/web-compose.sh <image> <output>" >&2
  exit 2
fi
image=$1
output=$2
case "$image" in
  *[!A-Za-z0-9._:/@-]* | "") echo "Not an image name: $image" >&2; exit 2 ;;
esac
template="$(dirname "$0")/../deploy/web/docker-compose.release.yml"
grep -q '${YAAR_WEB_IMAGE:-@IMAGE@}' "$template" || { echo "@IMAGE@ is missing in $template" >&2; exit 1; }
sed "s|\${YAAR_WEB_IMAGE:-@IMAGE@}|\${YAAR_WEB_IMAGE:-$image}|" "$template" > "$output"
if grep -q '@IMAGE@' "$output"; then echo "@IMAGE@ is still in $output" >&2; exit 1; fi
echo "Compose file $output names $image"
