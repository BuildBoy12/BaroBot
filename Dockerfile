FROM mcr.microsoft.com/dotnet/runtime:7.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:7.0 AS build
WORKDIR /src

ARG DISCORD_TOKEN
ARG DATABASE_PASSWORD

ENV DISCORD_TOKEN ${DISCORD_TOKEN?notset}
ENV DATABASE_PASSWORD ${DATABASE_PASSWORD?notset}

COPY ["BaroBot/BaroBot.csproj", "BaroBot/"]
RUN dotnet restore "BaroBot/BaroBot.csproj"
COPY . .
WORKDIR "/src/BaroBot"
RUN dotnet build "BaroBot.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "BaroBot.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "BaroBot.dll"]
