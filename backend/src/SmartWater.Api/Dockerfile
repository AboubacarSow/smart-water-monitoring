FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY backend/SmartWater.sln backend/SmartWater.sln
COPY backend/src backend/src
COPY backend/tests backend/tests

RUN dotnet restore backend/SmartWater.sln
RUN dotnet publish backend/src/SmartWater.Api/SmartWater.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .

EXPOSE 8080

ENTRYPOINT ["dotnet", "SmartWater.Api.dll"]