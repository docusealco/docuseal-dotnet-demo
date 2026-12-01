# syntax=docker/dockerfile:1

FROM node:26-alpine AS client

WORKDIR /app/client

COPY client/package.json client/package-lock.json ./

RUN npm ci

COPY client ./

RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build

WORKDIR /src

COPY EsignatureDemo.csproj ./

RUN dotnet restore

COPY --exclude=client . .
COPY --from=client /app/client/dist ./client/dist

RUN dotnet publish --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0

WORKDIR /app

COPY --from=build /app ./

USER $APP_UID

EXPOSE 8080

ENTRYPOINT ["dotnet", "EsignatureDemo.dll"]
