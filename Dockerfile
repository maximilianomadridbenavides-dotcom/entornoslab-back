FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json NuGet.Config ./
COPY backend/EntornosLab.Api/EntornosLab.Api.csproj backend/EntornosLab.Api/packages.lock.json backend/EntornosLab.Api/
RUN dotnet restore backend/EntornosLab.Api --locked-mode
COPY backend/EntornosLab.Api/ backend/EntornosLab.Api/
RUN dotnet publish backend/EntornosLab.Api --no-restore -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000
COPY --from=build /out/ ./
COPY deploy/supabase-root.crt ./certs/supabase-root.crt
USER $APP_UID
ENTRYPOINT ["dotnet", "EntornosLab.Api.dll"]
