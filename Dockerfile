# Build: restore first so the package layer is cached while the source changes
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/FasorHub/FasorHub.csproj src/FasorHub/
RUN dotnet restore src/FasorHub/FasorHub.csproj
COPY src/ src/
RUN dotnet publish src/FasorHub/FasorHub.csproj -c Release -o /app --no-restore

# Run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
EXPOSE 8080
ENTRYPOINT ["dotnet", "FasorHub.dll"]
