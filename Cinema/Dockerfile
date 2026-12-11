FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Cinema/Cinema.csproj Cinema/
RUN dotnet restore Cinema/Cinema.csproj

COPY Cinema/ Cinema/
RUN dotnet publish Cinema/Cinema.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080 8081
ENTRYPOINT ["dotnet", "Cinema.dll"]
