# syntax=docker/dockerfile:1

# ---- build ----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build
WORKDIR /src

# Restore first, from the project files only, so the package layer is cached until a project file changes.
COPY global.json ./
COPY src/CmuExplore.Domain/CmuExplore.Domain.csproj                 src/CmuExplore.Domain/
COPY src/CmuExplore.Application/CmuExplore.Application.csproj       src/CmuExplore.Application/
COPY src/CmuExplore.Infrastructure/CmuExplore.Infrastructure.csproj src/CmuExplore.Infrastructure/
COPY src/CmuExplore.API/CmuExplore.API.csproj                       src/CmuExplore.API/
RUN dotnet restore src/CmuExplore.API/CmuExplore.API.csproj

COPY src/ src/
RUN dotnet publish src/CmuExplore.API/CmuExplore.API.csproj \
        --configuration Release --no-restore --output /app /p:UseAppHost=false

# ---- runtime --------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime
WORKDIR /app

# Alpine images run in invariant globalization mode without ICU; the API needs no culture data.
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app .

# Image storage (Storage__LocalPath); owned by the app user so a fresh named volume is writable.
RUN mkdir -p /app/data/files && chown -R $APP_UID /app/data

# The non-root user that the .NET images provide.
USER $APP_UID
EXPOSE 8080

# Healthy only when the API answers and PostgreSQL is reachable.
HEALTHCHECK --interval=15s --timeout=10s --start-period=20s --retries=3 \
    CMD wget --quiet --spider http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "CmuExplore.API.dll"]
