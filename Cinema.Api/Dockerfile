FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Cinema.Api/Cinema.Api.csproj Cinema.Api/
RUN dotnet restore Cinema.Api/Cinema.Api.csproj

COPY Cinema.Api/ Cinema.Api/
RUN dotnet publish Cinema.Api/Cinema.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080 8081
ENTRYPOINT ["dotnet", "Cinema.Api.dll"]
