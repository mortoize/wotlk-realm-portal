# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY global.json NuGet.config Directory.Build.props VERSION ./
COPY src/RealmPortal.Contracts/RealmPortal.Contracts.csproj src/RealmPortal.Contracts/
COPY src/RealmPortal.Dummy/RealmPortal.Dummy.csproj src/RealmPortal.Dummy/
COPY src/RealmPortal.Native/RealmPortal.Native.csproj src/RealmPortal.Native/
COPY src/RealmPortal.Functions/RealmPortal.Functions.csproj src/RealmPortal.Functions/
RUN --mount=type=cache,id=realmportal-nuget,target=/root/.nuget/packages,sharing=locked dotnet restore src/RealmPortal.Functions/RealmPortal.Functions.csproj
COPY src/ src/
# Cache contents may be evicted independently of the earlier restore layer.
RUN --mount=type=cache,id=realmportal-nuget,target=/root/.nuget/packages,sharing=locked dotnet restore src/RealmPortal.Functions/RealmPortal.Functions.csproj --force && dotnet publish src/RealmPortal.Functions/RealmPortal.Functions.csproj -c Release --no-restore -o /app/functions /p:UseAppHost=false
FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4.1056.250-2-dotnet-isolated10.0 AS runtime
WORKDIR /home/site/wwwroot
RUN groupadd --gid 10001 portal && useradd --uid 10001 --gid 10001 --home-dir /home/portal --create-home portal && mkdir -p /home/site/wwwroot /home/site/portal-security /home/LogFiles /azure-functions-host/Secrets && chown -R 10001:10001 /home/site /home/LogFiles /azure-functions-host/Secrets
COPY --from=build --chown=10001:10001 /app/functions/ ./
ENV AzureWebJobsScriptRoot=/home/site/wwwroot FUNCTIONS_WORKER_RUNTIME=dotnet-isolated AzureWebJobsSecretStorageType=files ASPNETCORE_URLS=http://0.0.0.0:8080 HOME=/home/portal AzureFunctionsJobHost__Logging__FileLoggingMode=never
USER 10001:10001
EXPOSE 8080
ARG SOURCE_REVISION=development
ARG PRODUCT_VERSION=development
COPY README.md README.hu.md LICENSE CHANGELOG.md THIRD-PARTY-NOTICES.md CONTRIBUTING.md SECURITY.md SUPPORT.md VERSION global.json DESIGN.md PRODUCT.md /usr/share/doc/realmportal/
COPY docs/ /usr/share/doc/realmportal/docs/
COPY examples/ /usr/share/doc/realmportal/examples/
COPY deploy/ /usr/share/doc/realmportal/deploy/
COPY tools/client-media/README.md tools/client-media/LICENSE /usr/share/doc/realmportal/tools/client-media/
COPY docker/README.functions.md /usr/share/doc/realmportal/IMAGE.md
LABEL org.opencontainers.image.revision=$SOURCE_REVISION
LABEL org.opencontainers.image.source="https://github.com/mortoize/wotlk-realm-portal"
LABEL org.opencontainers.image.version=$PRODUCT_VERSION
LABEL org.opencontainers.image.title="RealmPortal Functions"
LABEL org.opencontainers.image.description="Private WotLK SQL, SOAP and portal persistence API"
LABEL org.opencontainers.image.authors="Mortoize"
LABEL org.opencontainers.image.licenses="MIT"
LABEL org.opencontainers.image.documentation="https://github.com/mortoize/wotlk-realm-portal/blob/main/docs/CONTAINER-IMAGES.md"
HEALTHCHECK --interval=10s --timeout=5s --start-period=30s --retries=8 CMD ["dotnet","/home/site/wwwroot/RealmPortal.Functions.dll","--healthcheck","http://localhost:8080/api/v1/health"]
