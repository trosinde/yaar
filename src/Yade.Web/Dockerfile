# YADE Web (change add-web-client). Build from the repository root:
#   docker build -f src/Yade.Web/Dockerfile -t yade-web .
# or with deploy/web/docker-compose.yml. The SDK builds, the ASP.NET runtime (Alpine) runs; git for the repository cache, curl for
# the health check. No secrets in the image: tokens and keys are entered in the web page and stored encrypted in /data.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG VERSION=0.0.0-dev
WORKDIR /src
COPY Directory.Build.props Directory.Build.targets Directory.Packages.props .editorconfig ./
COPY src/Yade.Core/ src/Yade.Core/
COPY src/Yade.Copilot/ src/Yade.Copilot/
COPY src/Yade.Application/ src/Yade.Application/
COPY src/Yade.Web/ src/Yade.Web/
RUN dotnet restore src/Yade.Web/Yade.Web.csproj
RUN dotnet publish src/Yade.Web/Yade.Web.csproj -c Release --no-restore -o /app -p:Version=$VERSION

# Alpine: its git is 2.44 or newer, which the repository cache needs (--no-lazy-fetch); the Ubuntu image ships 2.43.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
RUN apk add --no-cache git curl icu-libs \
    && adduser -D -u 10001 -s /sbin/nologin yade \
    && mkdir -p /data \
    && chown yade:yade /data
COPY --from=build /app /app
COPY src/Yade.Web/yade-web.sh /usr/local/bin/yade-web
RUN chmod 0755 /usr/local/bin/yade-web
ENV YADE_WEB_DATA=/data \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    YADE_WEB_PORT=8443 \
    ASPNETCORE_URLS= \
    ASPNETCORE_HTTP_PORTS= \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
USER yade
VOLUME /data
EXPOSE 8443
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsk https://localhost:8443/health || exit 1
ENTRYPOINT ["yade-web"]
