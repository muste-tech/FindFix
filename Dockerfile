# FindFix — production image
# Build:  docker build -t findfix .
# Run:    docker compose up -d        (see docker-compose.yml + .env.example)
#    or:  docker run -e ConnectionStrings__DefaultConnection="..." -p 8080:8080 findfix

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so this layer is cached until the project file changes.
COPY FindFix/FindFix.csproj FindFix/
RUN dotnet restore FindFix/FindFix.csproj

COPY FindFix/ FindFix/
# The test project is not needed in the image; publish only the web app.
RUN dotnet publish FindFix/FindFix.csproj -c Release -o /app --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# curl is only for the container HEALTHCHECK.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

# Persistent data: uploaded photos/certificates (Storage:Root) and
# data-protection keys (Storage:KeysPath). Mount a volume here in compose.
RUN mkdir -p /data/uploads /data/keys \
    && adduser --disabled-password --gecos "" appuser \
    && chown -R appuser:appuser /data /app
USER appuser

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080 \
    Storage__Root=/data \
    Storage__KeysPath=/data/keys \
    Database__ApplyMigrations=true \
    DOTNET_EnableDiagnostics=0

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=10s --start-period=60s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "FindFix.dll"]
