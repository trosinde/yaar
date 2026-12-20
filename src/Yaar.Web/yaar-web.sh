#!/bin/sh
# yaar-web: starts YAAR Web, or runs one of its commands (reset-admin) inside the container.
exec dotnet /app/Yaar.Web.dll "$@"
