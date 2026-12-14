FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER app
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY . .
RUN dotnet restore "./CleanArchitecture.Presentation.API/CleanArchitecture.Presentation.API.csproj"
WORKDIR "/src/CleanArchitecture.Presentation.API"
RUN dotnet build "./CleanArchitecture.Presentation.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./CleanArchitecture.Presentation.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
# Das Basis-Image enthält die Korrektur für CVE-2026-136270 (glibc) noch nicht, Ubuntu liefert sie aber schon. Entfernen,
# sobald mcr.microsoft.com/dotnet/aspnet:11.0 mindestens 2.43-2ubuntu2.8 mitbringt.
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends --only-upgrade libc6 libc-bin libc-gconv-modules-extra \
    && rm -rf /var/lib/apt/lists/*
USER app
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "CleanArchitecture.Presentation.API.dll"]
