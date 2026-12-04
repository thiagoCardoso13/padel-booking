# API image. Build from the repository root: docker build -t padel-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props .editorconfig PadelBooking.slnx ./
COPY src/Padel.Domain/Padel.Domain.csproj src/Padel.Domain/
COPY src/Padel.Application/Padel.Application.csproj src/Padel.Application/
COPY src/Padel.Infrastructure/Padel.Infrastructure.csproj src/Padel.Infrastructure/
COPY src/Padel.Api/Padel.Api.csproj src/Padel.Api/
RUN dotnet restore src/Padel.Api/Padel.Api.csproj
COPY src/ src/
RUN dotnet publish src/Padel.Api/Padel.Api.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS run
WORKDIR /app
COPY --from=build /out .
# The image runs as the non-root user the base image provides.
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Database__MigrateOnStart=true
EXPOSE 8080
ENTRYPOINT ["dotnet", "Padel.Api.dll"]
