FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Cards.Api/Cards.Api.csproj src/Cards.Api/
RUN dotnet restore src/Cards.Api/Cards.Api.csproj
COPY src/ src/
RUN dotnet publish src/Cards.Api/Cards.Api.csproj -c Release --no-restore -o /out/app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /out/app ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Cards.Api.dll"]
