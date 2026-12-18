FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props ./
COPY src/SmartBakery.Domain/SmartBakery.Domain.csproj src/SmartBakery.Domain/
COPY src/SmartBakery.Application/SmartBakery.Application.csproj src/SmartBakery.Application/
COPY src/SmartBakery.Infrastructure/SmartBakery.Infrastructure.csproj src/SmartBakery.Infrastructure/
COPY src/SmartBakery.API/SmartBakery.API.csproj src/SmartBakery.API/
RUN dotnet restore src/SmartBakery.API/SmartBakery.API.csproj

COPY src/ src/
RUN dotnet publish src/SmartBakery.API/SmartBakery.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SmartBakery.API.dll"]
