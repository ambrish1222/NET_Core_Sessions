# Session 18 (slide 15): build -> test -> publish -> run. Build context is the repository root:
#   docker build -t taskmaster-api .
# Tests run in CI (see .github/workflows/ci.yml) BEFORE this image is built; the image only contains the published API.

# ---- build + publish ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy the project file first so the restore layer is cached until a package changes.
COPY src/TaskMaster.Api.Session20/TaskMaster.Api.Session20.csproj src/TaskMaster.Api.Session20/
RUN dotnet restore src/TaskMaster.Api.Session20/TaskMaster.Api.Session20.csproj

COPY src/TaskMaster.Api.Session20/ src/TaskMaster.Api.Session20/
RUN dotnet publish src/TaskMaster.Api.Session20/TaskMaster.Api.Session20.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Plain http inside the container: TLS ends at the reverse proxy / load balancer (see docs/deployment.md).
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    Hosting__HttpsRedirection=false

# No secrets here: ConnectionStrings__Default, Jwt__SigningKey and Cors__AllowedOrigins__0 are supplied at run time.
EXPOSE 8080

# The aspnet image ships a non-root user; the API does not need root.
USER $APP_UID
ENTRYPOINT ["dotnet", "TaskMaster.Api.Session20.dll"]
