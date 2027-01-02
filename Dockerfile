# Stage 1: Build Tailwind CSS v4 (runs natively on builder host)
FROM --platform=$BUILDPLATFORM node:22-alpine AS css
WORKDIR /app/src/EdgeProfileEditor.Web

COPY src/EdgeProfileEditor.Web/package.json src/EdgeProfileEditor.Web/package-lock.json ./
RUN npm ci

COPY src/EdgeProfileEditor.Web/Styles ./Styles
COPY src/EdgeProfileEditor.Web/Components ./Components
RUN npm run build:css

# Stage 2: Build and publish .NET 10 Blazor Web App (runs natively on builder host)
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY EdgeProfileEditor.sln ./
COPY src/EdgeProfileEditor.Core/EdgeProfileEditor.Core.csproj src/EdgeProfileEditor.Core/
COPY src/EdgeProfileEditor.Web/EdgeProfileEditor.Web.csproj src/EdgeProfileEditor.Web/
RUN dotnet restore src/EdgeProfileEditor.Web/EdgeProfileEditor.Web.csproj

COPY src/ src/
COPY --from=css /app/src/EdgeProfileEditor.Web/wwwroot/css/app.css src/EdgeProfileEditor.Web/wwwroot/css/app.css

RUN dotnet publish src/EdgeProfileEditor.Web/EdgeProfileEditor.Web.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    -p:UseAppHost=false

# Stage 3: Runtime image (matches TARGETPLATFORM, e.g., linux/amd64, linux/arm64)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

COPY --from=build /app/publish .
RUN mkdir -p /app/backups && chown -R $APP_UID:$APP_UID /app/backups
USER $APP_UID

ENTRYPOINT ["dotnet", "EdgeProfileEditor.Web.dll"]
