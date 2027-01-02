# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy central build & package management props + lock files
COPY Directory.Build.props Directory.Packages.props ./
COPY src/DucDang.Platform/DucDang.Platform.csproj src/DucDang.Platform/packages.lock.json src/DucDang.Platform/
COPY samples/Sample.Contracts/Sample.Contracts.csproj samples/Sample.Contracts/packages.lock.json samples/Sample.Contracts/
COPY samples/Sample.ReadHost/Sample.ReadHost.csproj samples/Sample.ReadHost/packages.lock.json samples/Sample.ReadHost/

RUN dotnet restore samples/Sample.ReadHost/Sample.ReadHost.csproj

COPY src/DucDang.Platform/ src/DucDang.Platform/
COPY samples/Sample.Contracts/ samples/Sample.Contracts/
COPY samples/Sample.ReadHost/ samples/Sample.ReadHost/

RUN dotnet publish samples/Sample.ReadHost/Sample.ReadHost.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Sample.ReadHost.dll"]
