FROM mcr.microsoft.com/dotnet/runtime:11.0 AS base
ENV BAROBOT_STATE_DIR=/var/lib/barobot
RUN apt-get update && apt-get install -y --no-install-recommends openssh-client && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /var/lib/barobot/quote-deletes && chown -R "$APP_UID" /var/lib/barobot
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["BaroBot/BaroBot.csproj", "BaroBot/"]
RUN dotnet restore "BaroBot/BaroBot.csproj"
COPY . .
WORKDIR "/src/BaroBot"
RUN dotnet build "./BaroBot.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./BaroBot.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "BaroBot.dll"]
