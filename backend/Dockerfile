FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ParksolOccupancy.sln ./
COPY src/ParksolOccupancy.Domain/ParksolOccupancy.Domain.csproj src/ParksolOccupancy.Domain/
COPY src/ParksolOccupancy.Application/ParksolOccupancy.Application.csproj src/ParksolOccupancy.Application/
COPY src/ParksolOccupancy.Infrastructure/ParksolOccupancy.Infrastructure.csproj src/ParksolOccupancy.Infrastructure/
COPY src/ParksolOccupancy.Api/ParksolOccupancy.Api.csproj src/ParksolOccupancy.Api/
COPY tests/ParksolOccupancy.Tests/ParksolOccupancy.Tests.csproj tests/ParksolOccupancy.Tests/
RUN dotnet restore src/ParksolOccupancy.Api/ParksolOccupancy.Api.csproj
COPY src/ src/
RUN dotnet publish src/ParksolOccupancy.Api/ParksolOccupancy.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "ParksolOccupancy.Api.dll"]
