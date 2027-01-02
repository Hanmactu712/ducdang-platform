# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy central build & package management props + lock files
COPY Directory.Build.props Directory.Packages.props ./
COPY src/DucDang.Platform/DucDang.Platform.csproj src/DucDang.Platform/packages.lock.json src/DucDang.Platform/
COPY samples/Sample.Contracts/Sample.Contracts.csproj samples/Sample.Contracts/packages.lock.json samples/Sample.Contracts/
COPY samples/Sample.WriteHost/Sample.WriteHost.csproj samples/Sample.WriteHost/packages.lock.json samples/Sample.WriteHost/

RUN dotnet restore samples/Sample.WriteHost/Sample.WriteHost.csproj

COPY src/DucDang.Platform/ src/DucDang.Platform/
COPY samples/Sample.Contracts/ samples/Sample.Contracts/
COPY samples/Sample.WriteHost/ samples/Sample.WriteHost/

RUN dotnet publish samples/Sample.WriteHost/Sample.WriteHost.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
RUN mkdir -p /app/storage && chown -R $APP_UID:$APP_UID /app/storage
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Sample.WriteHost.dll"]
