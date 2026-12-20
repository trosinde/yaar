#!/bin/sh
# The files of YAAR Web a release must carry before its draft flag goes (change publish-web-image, task 3.2): the Compose
# file, the image as a file and its SBOM, each also listed in SHA256SUMS.txt.
# Usage: sh build/check-web-release.sh <folder with the release's files or their names> <version>
set -eu
if [ "$#" -ne 2 ]; then
  echo "Usage: sh build/check-web-release.sh <folder> <version>" >&2
  exit 2
fi
folder=$1
version=$2
missing=0
for name in "yaar-web-$version-compose.yml" "yaar-web-$version-image.tar.gz" "yaar-web-$version-sbom.cdx.json"; do
  if [ ! -e "$folder/$name" ]; then
    echo "::error::Mandatory file missing in the release: $name"
    missing=1
  elif ! grep -q "  $name\$" "$folder/SHA256SUMS.txt" 2>/dev/null; then
    echo "::error::$name is not listed in SHA256SUMS.txt"
    missing=1
  fi
done
if [ "$missing" -ne 0 ]; then
  echo "YAAR Web is not complete; the release stays a draft." >&2
  exit 1
fi
echo "YAAR Web files of $version: OK"
