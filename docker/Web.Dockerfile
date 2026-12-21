# syntax=docker/dockerfile:1
FROM node:22-bookworm-slim AS client
WORKDIR /assets
COPY package.json package-lock.json ./
RUN npm ci
COPY client/ client/
COPY scripts/build-client.mjs scripts/check-locales.mjs scripts/
COPY src/RealmPortal.Web/Localization/ src/RealmPortal.Web/Localization/
RUN npm run check:locales
RUN npm run build:client
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY global.json NuGet.config Directory.Build.props VERSION ./
COPY src/RealmPortal.Contracts/RealmPortal.Contracts.csproj src/RealmPortal.Contracts/
COPY src/RealmPortal.Web/RealmPortal.Web.csproj src/RealmPortal.Web/
RUN --mount=type=cache,id=realmportal-nuget,target=/root/.nuget/packages,sharing=locked dotnet restore src/RealmPortal.Web/RealmPortal.Web.csproj
COPY src/RealmPortal.Contracts/ src/RealmPortal.Contracts/
COPY src/RealmPortal.Web/ src/RealmPortal.Web/
COPY deploy/sql/portal-security-grants.example.sql deploy/sql/
COPY --from=client /assets/src/RealmPortal.Web/wwwroot/js/ src/RealmPortal.Web/wwwroot/js/
# Cache contents may be evicted independently of the earlier restore layer.
RUN --mount=type=cache,id=realmportal-nuget,target=/root/.nuget/packages,sharing=locked dotnet restore src/RealmPortal.Web/RealmPortal.Web.csproj --force && dotnet publish src/RealmPortal.Web/RealmPortal.Web.csproj -c Release --no-restore -o /app/web /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS runtime
WORKDIR /app
COPY --from=build --chown=1654:1654 /app/web/ ./
RUN mkdir -p /home/app/keys && chown 1654:1654 /home/app/keys
ENV ASPNETCORE_HTTP_PORTS=8080 DataProtectionPath=/home/app/keys
USER 1654:1654
EXPOSE 8080
ARG SOURCE_REVISION=development
ARG PRODUCT_VERSION=development
COPY README.md README.hu.md LICENSE CHANGELOG.md THIRD-PARTY-NOTICES.md CONTRIBUTING.md SECURITY.md SUPPORT.md VERSION global.json DESIGN.md PRODUCT.md /usr/share/doc/realmportal/
COPY docs/ /usr/share/doc/realmportal/docs/
COPY examples/ /usr/share/doc/realmportal/examples/
COPY deploy/ /usr/share/doc/realmportal/deploy/
COPY tools/client-media/README.md tools/client-media/LICENSE /usr/share/doc/realmportal/tools/client-media/
COPY docker/README.web.md /usr/share/doc/realmportal/IMAGE.md
LABEL org.opencontainers.image.revision=$SOURCE_REVISION
LABEL org.opencontainers.image.source="https://github.com/mortoize/wotlk-realm-portal"
LABEL org.opencontainers.image.version=$PRODUCT_VERSION
LABEL org.opencontainers.image.title="RealmPortal Web"
LABEL org.opencontainers.image.description="Self-hosted WotLK player and administrator portal"
LABEL org.opencontainers.image.authors="Mortoize"
LABEL org.opencontainers.image.licenses="MIT"
LABEL org.opencontainers.image.documentation="https://github.com/mortoize/wotlk-realm-portal/blob/main/docs/CONTAINER-IMAGES.md"
HEALTHCHECK --interval=10s --timeout=5s --start-period=20s --retries=5 CMD ["dotnet","RealmPortal.Web.dll","--healthcheck","http://localhost:8080/health"]
ENTRYPOINT ["dotnet","RealmPortal.Web.dll"]
