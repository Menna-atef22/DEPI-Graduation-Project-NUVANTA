# Build from the repository root:  docker build -f backend/Dockerfile -t nuvanta-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Nuvanta.slnx ./
COPY backend/Nuvanta.Domain/Nuvanta.Domain.csproj backend/Nuvanta.Domain/
COPY backend/Nuvanta.Application/Nuvanta.Application.csproj backend/Nuvanta.Application/
COPY backend/Nuvanta.Infrastructure/Nuvanta.Infrastructure.csproj backend/Nuvanta.Infrastructure/
COPY backend/Nuvanta.API/Nuvanta.API.csproj backend/Nuvanta.API/
RUN dotnet restore backend/Nuvanta.API/Nuvanta.API.csproj
COPY backend/ backend/
RUN dotnet publish backend/Nuvanta.API/Nuvanta.API.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# secrets (ConnectionStrings__DefaultConnection, Jwt__Key) are injected as environment variables, never baked in
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Nuvanta.API.dll"]
