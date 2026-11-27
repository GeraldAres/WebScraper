# syntax=docker/dockerfile:1

FROM node:22-bookworm-slim AS node

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY --from=node /usr/local /usr/local
COPY NovelReader.sln Directory.Build.props ./
COPY src/NovelReader.Shared/NovelReader.Shared.csproj src/NovelReader.Shared/
COPY src/NovelReader.Client/NovelReader.Client.csproj src/NovelReader.Client/
COPY src/NovelReader.Client/package.json src/NovelReader.Client/
COPY src/NovelReader.Server/NovelReader.Server.csproj src/NovelReader.Server/
COPY tests/NovelReader.Tests/NovelReader.Tests.csproj tests/NovelReader.Tests/
RUN dotnet restore NovelReader.sln
COPY src src
COPY tests tests
WORKDIR /src/src/NovelReader.Client
RUN npm install
WORKDIR /src
RUN dotnet publish src/NovelReader.Server/NovelReader.Server.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "NovelReader.Server.dll"]
