FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY src/DotPlanner.Domain/DotPlanner.Domain.csproj src/DotPlanner.Domain/
COPY src/DotPlanner.Application/DotPlanner.Application.csproj src/DotPlanner.Application/
COPY src/DotPlanner.Infrastructure/DotPlanner.Infrastructure.csproj src/DotPlanner.Infrastructure/
COPY src/DotPlanner.Web/DotPlanner.Web.csproj src/DotPlanner.Web/
RUN dotnet restore src/DotPlanner.Web/DotPlanner.Web.csproj
COPY src/ src/
WORKDIR /src/src/DotPlanner.Web
RUN dotnet publish DotPlanner.Web.csproj -c $BUILD_CONFIGURATION -o /app/publish --no-restore

FROM base AS final
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "DotPlanner.Web.dll"]