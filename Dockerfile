FROM node:24-alpine AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json ./
COPY backend/ControlFinanzas.Api/ControlFinanzas.Api.csproj backend/ControlFinanzas.Api/
RUN dotnet restore backend/ControlFinanzas.Api/ControlFinanzas.Api.csproj
COPY backend/ControlFinanzas.Api/ backend/ControlFinanzas.Api/
COPY --from=frontend /src/frontend/dist/ backend/ControlFinanzas.Api/wwwroot/
RUN dotnet publish backend/ControlFinanzas.Api/ControlFinanzas.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish ./
ENV ASPNETCORE_URLS=http://0.0.0.0:5032
EXPOSE 5032
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsS http://127.0.0.1:5032/health/ready || exit 1
ENTRYPOINT ["dotnet", "ControlFinanzas.Api.dll"]
