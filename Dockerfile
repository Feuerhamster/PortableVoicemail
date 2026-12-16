FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*


WORKDIR /app
EXPOSE 8080
EXPOSE 8081

# rtp ports
EXPOSE 40000
EXPOSE 40001

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["PortableVoicemail.csproj", "./"]
RUN dotnet restore "PortableVoicemail.csproj"
COPY . .
WORKDIR "/src/"
RUN dotnet build "./PortableVoicemail.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./PortableVoicemail.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

RUN mkdir -p /app/data/keys && chown -R $APP_UID:$APP_UID /app/data

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
  CMD curl -fsS http://localhost:8080/status/healthcheck || exit 1
    
ENTRYPOINT ["dotnet", "PortableVoicemail.dll"]
