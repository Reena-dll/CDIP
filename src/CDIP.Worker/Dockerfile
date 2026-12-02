FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY . .

RUN dotnet publish src/CDIP.Worker/CDIP.Worker.csproj \
    -c Release \
    -o /app/publish \
    --self-contained false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final

WORKDIR /app

COPY --from=build /app/publish .

USER root

RUN mkdir -p /app/storage && \
    chown $APP_UID /app/storage

USER $APP_UID

ENTRYPOINT ["dotnet", "CDIP.Worker.dll"]