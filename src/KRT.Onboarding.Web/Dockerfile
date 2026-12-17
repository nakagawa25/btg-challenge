# Build context: repository root (docker build -f src/KRT.Onboarding.Web/Dockerfile .)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source

COPY global.json nuget.config Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/KRT.Onboarding.Domain/KRT.Onboarding.Domain.csproj src/KRT.Onboarding.Domain/
COPY src/KRT.Onboarding.Service/KRT.Onboarding.Service.csproj src/KRT.Onboarding.Service/
COPY src/KRT.Onboarding.Infrastructure/KRT.Onboarding.Infrastructure.csproj src/KRT.Onboarding.Infrastructure/
COPY src/KRT.Onboarding.Web/KRT.Onboarding.Web.csproj src/KRT.Onboarding.Web/
RUN dotnet restore src/KRT.Onboarding.Web/KRT.Onboarding.Web.csproj

COPY src/ src/
RUN dotnet publish src/KRT.Onboarding.Web/KRT.Onboarding.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "KRT.Onboarding.Web.dll"]
