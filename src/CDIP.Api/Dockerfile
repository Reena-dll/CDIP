FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY . .

RUN dotnet publish src/CDIP.Api/CDIP.Api.csproj \
    -c Release \
    -o /app/publish \
    --self-contained false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

WORKDIR /app

COPY --from=build /app/publish .

USER root

RUN mkdir -p /app/storage && \
    chown $APP_UID /app/storage

USER $APP_UID

ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "CDIP.Api.dll"]