# DotPlanner

DotPlanner is a self-hostable Kanban application built as a .NET modular monolith. The ASP.NET Core host serves a server-rendered Blazor Web App and uses the same Application layer as future versioned REST endpoints.

## Database configuration

Set `ConnectionStrings__DefaultConnection` to configure the database connection. PostgreSQL is the default provider; set `Database__Provider` to `SqlServer` (also accepts `MSSQL`) to use SQL Server instead. PostgreSQL also accepts `PostgreSQL` or `Postgres` explicitly. The host applies the matching provider-specific EF Core migrations at startup. Startup fails with an actionable error if the connection string is missing or the provider is unsupported.

### Local database for development

The database listens only on `127.0.0.1:5432` and persists data in the `dotplanner-local-postgresql` named volume. The following starts it and runs the web app from the repository root, using the development-only password `dotplanner-local-dev-only` unless `POSTGRES_PASSWORD` is set:

```sh
export POSTGRES_PASSWORD="${POSTGRES_PASSWORD:-dotplanner-local-dev-only}"
docker compose -f deploy/docker-compose.local.yml up -d
Database__Provider=PostgreSQL \
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=dotplanner;Username=dotplanner;Password=${POSTGRES_PASSWORD}" \
dotnet run --project src/DotPlanner.Web
```

The `DotPlanner.Web` launch profile in `src/DotPlanner.Web/Properties/launchSettings.json` uses the same development-only PostgreSQL defaults for IDE launches and opts into automatic local Compose startup. With this profile, the app starts the database and waits for it to become healthy before applying migrations. Other Development launches—including server-side Development environments—do not start Compose unless `LocalDevelopmentDatabase__Start=true` is explicitly configured. Docker must be installed and running when opted in; if you use a custom `POSTGRES_PASSWORD`, set it in the launch environment and update the launch profile’s connection string to match. SQL Server and non-Development launches do not start this local database.

The app applies PostgreSQL migrations at startup. Stop the database with `docker compose -f deploy/docker-compose.local.yml down`; this keeps the named volume and its data. The password is only applied when PostgreSQL initializes an empty volume, so changing `POSTGRES_PASSWORD` later does not rotate an existing database password. To delete the local database data as well, use `down -v`.

### Production database configuration

For production, set `Database__Provider` and `ConnectionStrings__DefaultConnection` through the deployment platform’s secret/configuration mechanism. Use the database host reachable from the app container, require TLS with certificate validation, and do not use the local development password or commit real credentials. Example connection-string shapes (replace placeholders using your secret manager):

```text
Database__Provider=PostgreSQL
ConnectionStrings__DefaultConnection=Host=<postgres-host>;Port=5432;Database=dotplanner;Username=<app-user>;Password=<secret>;SSL Mode=VerifyFull
```

```text
Database__Provider=SqlServer
ConnectionStrings__DefaultConnection=Server=<sqlserver-host>,1433;Database=DotPlanner;User Id=<app-user>;Password=<secret>;Encrypt=True;TrustServerCertificate=False
```

The application applies the selected provider’s migrations at startup, so the application database identity needs the required schema migration permissions. PostgreSQL and SQL Server have separate migration histories; changing providers does not move existing data, so plan an explicit data migration when switching. Use production-grade backups and avoid starting multiple new app instances simultaneously during a schema migration.

The full-stack Compose examples are in `deploy/docker-compose.postgresql.yml` and `deploy/docker-compose.sqlserver.yml`. Set `POSTGRES_PASSWORD` or `MSSQL_SA_PASSWORD` before starting the matching example; both persist database files in named volumes and wait for database health checks before launching the app. These examples are useful for local containerized testing, but production deployments should inject secrets securely and configure the production database endpoint and TLS options as above.

## Sign-in configuration

Local accounts are backed by ASP.NET Core Identity. To enable OpenID Connect, configure `Authentication__OpenIdConnect__Authority`, `Authentication__OpenIdConnect__ClientId`, and `Authentication__OpenIdConnect__ClientSecret`. Leave the Authority unset to run with local-account support only. A signed-in local user can explicitly connect an OIDC login; an existing email is never silently linked to a different account.

## REST API and integration tokens

The versioned API is rooted at `/api/v1`. It supports Organisation, Workspace, and Project views and creation, Organisation/Workspace membership management, Project-level visibility restrictions, Project board/task reads, task creation and updates, and `/me/tasks`. Browser/API account requests use the Identity application cookie.

Organisation administrators can issue, list, and revoke integration tokens at `/api/v1/organisations/{organisationId}/integration-tokens`. The plaintext secret is returned only when issued; send it as `Authorization: Bearer dpt_...`. Tokens store only a SHA-256 hash, are checked for revocation on every request, and are limited to the creator’s current Organisation/Workspace/Project visibility plus their granted `OrganisationRead`, `WorkspaceRead`, `ProjectRead`, `TaskRead`, and `TaskWrite` permissions. The board endpoint requires both `ProjectRead` and `TaskRead` because it includes task data.

## Contributor guidance

Repository-wide architecture and implementation rules are documented in [`AGENTS.md`](AGENTS.md). User-facing Blazor and CSS conventions are in the [Web App Style Guide](docs/WEB_STYLE_GUIDE.md).

## Build and test

```sh
dotnet test DotPlanner.slnx
docker build -t dotplanner .
```