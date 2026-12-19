#!/bin/sh
# yade-web: starts YADE Web, or runs one of its commands (reset-admin) inside the container.
exec dotnet /app/Yade.Web.dll "$@"
