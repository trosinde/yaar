#!/bin/sh
# Checks a started YAAR Web: /health answers, and the style sheets and the script of the page arrive with content. The pages
# render on the server and work without them, so /health alone passes an image that serves them empty.
# Usage: sh build/check-web-started.sh [base URL]   (default https://localhost:8443)
set -eu
base=${1:-https://localhost:8443}
curl -fsk "$base/health" >/dev/null
for file in app.css tokens.css _framework/blazor.web.js; do
    size=$(curl -fsk "$base/$file" | wc -c)
    if [ "$size" -eq 0 ]; then
        echo "::error::$base/$file is empty"
        exit 1
    fi
    echo "$file: $size bytes"
done
