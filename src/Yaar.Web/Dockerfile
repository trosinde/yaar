# YAAR Web (change add-web-client). Build from the repository root:
#   docker build -f src/Yaar.Web/Dockerfile -t yaar-web .
# or with deploy/web/docker-compose.yml. The SDK builds, the ASP.NET runtime (Alpine) runs; git for the repository cache, curl for
# the health check. Both base images are fixed by digest; Dependabot proposes newer ones (change publish-web-image, D7).
# apk upgrade takes the fixes Alpine has before the base image has them (change patch-web-base-packages).
# No secrets in the image: tokens and keys are entered in the web page and stored encrypted in /data.
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
ARG VERSION=0.0.0-dev
WORKDIR /src
COPY Directory.Build.props Directory.Build.targets Directory.Packages.props .editorconfig ./
COPY src/Yaar.Core/ src/Yaar.Core/
COPY src/Yaar.Copilot/ src/Yaar.Copilot/
COPY src/Yaar.Application/ src/Yaar.Application/
COPY src/Yaar.Web/ src/Yaar.Web/
RUN dotnet restore src/Yaar.Web/Yaar.Web.csproj
RUN dotnet publish src/Yaar.Web/Yaar.Web.csproj -c Release --no-restore -o /app -p:Version=$VERSION

# Alpine: its git is 2.44 or newer, which the repository cache needs (--no-lazy-fetch); the Ubuntu image ships 2.43.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:9dd98219c969bce690111b002347724bbcb903c4604ec3bd09b452ed640b816a
RUN apk upgrade --no-cache \
    && apk add --no-cache git curl icu-libs \
    && adduser -D -u 10001 -s /sbin/nologin yaar \
    && mkdir -p /data \
    && chown yaar:yaar /data
COPY --from=build /app /app
# The content root is the working folder: without it ASP.NET looks for wwwroot in / and serves CSS and scripts empty.
WORKDIR /app
COPY src/Yaar.Web/yaar-web.sh /usr/local/bin/yaar-web
RUN chmod 0755 /usr/local/bin/yaar-web
ENV YAAR_WEB_DATA=/data \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    YAAR_WEB_PORT=8443 \
    ASPNETCORE_URLS= \
    ASPNETCORE_HTTP_PORTS= \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
USER yaar
VOLUME /data
EXPOSE 8443
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsk https://localhost:8443/health || exit 1
ENTRYPOINT ["yaar-web"]
