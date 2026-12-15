# ---- Frontend (Angular) ----
FROM node:24-alpine AS frontend
WORKDIR /src/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npx ng build --configuration production

# ---- Backend (.NET 8) ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend
WORKDIR /src
COPY backend/ ./backend/
RUN dotnet publish backend/src/CalculoDespesas.Api/CalculoDespesas.Api.csproj -c Release -o /app
COPY --from=frontend /src/frontend/dist/frontend/browser /app/wwwroot

# ---- Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=backend /app ./
ENV DATA_DIR=/data \
    ASPNETCORE_ENVIRONMENT=Production \
    PORT=8080
VOLUME ["/data"]
EXPOSE 8080
ENTRYPOINT ["dotnet", "CalculoDespesas.Api.dll"]
