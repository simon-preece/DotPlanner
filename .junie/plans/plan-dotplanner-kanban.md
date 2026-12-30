---
sessionId: session-261230-105227-1y01
---

# Requirements

### Goal
Plan a self-hostable, open-source Kanban application built with .NET, with REST APIs as a first-class interface and a Blazor server-rendered UI.

### Scope
- Organize work as `Team → Workspace → Project`; accounts may belong to multiple Teams and must have a Team membership to access Team data.
- Give each Project a Kanban board with a fixed initial set of task fields and workflow columns.
- Inherit Project visibility from Workspace access by default, with optional Project-level restrictions. All board, task, and summary views must respect the same access rules.
- Provide Team and Workspace views, project boards, and a “My Tasks” view limited to tasks in Projects the signed-in user can access.
- Support local accounts and OpenID Connect sign-in, plus revocable Team-scoped integration tokens for external API clients.
- Run as a Dockerized application and support PostgreSQL or Microsoft SQL Server selected through deployment configuration.

### Out of Scope for the Initial Release
- User-defined task schemas, board layouts, or workflow columns; start with a consistent fixed structure and leave customization for a later iteration.
- Blazor WebAssembly or a separately deployed UI/API; no offline or client-only requirement currently justifies these additions.

# Technical Design

### Current Implementation
`DotPlanner.slnx` is an empty solution and the repository contains no application source, tests, or existing architectural patterns. This plan establishes the initial structure rather than extending existing implementations.

### Key Decisions
- Use a Clean Architecture modular monolith: one ASP.NET Core host serves the REST API and Blazor Web App with SSR/Interactive Server rendering. Keep the Domain independent of frameworks; Application owns use cases and ports; Infrastructure implements persistence and identity integrations; Web is the composition root and presentation layer.
- Model Team membership separately from the account so one account can participate in multiple Teams. Workspace access grants access to contained Projects by default; an explicit Project restriction narrows that access.
- Use ASP.NET Core Identity for local accounts and OIDC sign-in. Authenticate integration clients with revocable, Team-scoped tokens; store token hashes rather than usable secrets and constrain token permissions.
- Use EF Core behind the Infrastructure boundary. Select the PostgreSQL or SQL Server provider at startup from configuration and maintain provider-appropriate migrations; do not assume one provider’s migration set is portable to the other.
- Keep browser rendering server-side. The Web UI and REST endpoints invoke the same Application use cases; external clients use the versioned API.

### Proposed Contracts and Behavior
- REST API examples: `POST /api/v1/projects/{projectId}/tasks`, `GET /api/v1/projects/{projectId}/tasks`, and `GET /api/v1/me/tasks`.
- Resolve the caller’s Team and Workspace/Project access in shared Application authorization/query paths. Filter “My Tasks” and all other task reads before results reach either API responses or UI components.
- Configure provider selection and connection details through environment-backed settings such as `Database__Provider` and `ConnectionStrings__DefaultConnection`; document valid provider values and deployment configuration.

### Architecture
```mermaid
graph LR
Browser --> WebHost
Integrations --> WebHost
WebHost --> Application
Application --> Domain
Application -.ports implemented by.-> Infrastructure
WebHost -.composition root.-> Infrastructure
Infrastructure --> Database
```

### File Structure
- `DotPlanner.slnx`
- `src/DotPlanner.Domain/` — entities, value objects, and domain invariants.
- `src/DotPlanner.Application/` — use cases, access-aware queries, and ports.
- `src/DotPlanner.Infrastructure/` — EF Core persistence, provider-specific migrations, Identity/OIDC integration, and integration-token storage.
- `src/DotPlanner.Web/` — ASP.NET Core host, REST endpoints, authentication setup, and Blazor SSR pages/components.
- `tests/DotPlanner.Domain.Tests/`, `tests/DotPlanner.Application.Tests/`, and `tests/DotPlanner.IntegrationTests/`.
- Root-level `Dockerfile` and deployment examples/configuration for both database providers.

# Testing

### Validation Approach
- Add unit tests for domain invariants and Application use cases, plus integration tests for persistence, authentication, and access-filtered API behavior.
- Validate both supported database-provider configurations and their migration paths; build and run the Docker image with deployment-provided settings.

### Key Scenarios
- A user belonging to multiple Teams can work in the selected Team without seeing another Team’s data.
- Workspace members can see Projects and tasks in that Workspace; a Project restriction blocks users without Project access.
- “My Tasks” returns assigned tasks only from Projects visible to the current user, and the same rule applies to API reads.
- A valid Team-scoped integration token can create tasks only within its permitted Team/scope; revoked or invalid tokens are rejected.
- Local and OIDC sign-in both produce the correct user and membership context.
- PostgreSQL and SQL Server can each be selected through configuration and initialize from their respective migrations.

### Edge Cases
- Users with no Team or Workspace access receive no protected data.
- A task assignment does not grant visibility to an otherwise inaccessible Project.
- Invalid provider configuration, missing connection settings, and unsupported provider names fail with actionable startup errors.

# Delivery Steps

### ✓ Step 1: Establish the domain and application core
The solution contains framework-independent domain rules and Application use cases for the Team-to-Workspace-to-Project workflow.

- Add `DotPlanner.Domain` and `DotPlanner.Application` projects to `DotPlanner.slnx`.
- Model accounts’ Team memberships, workspace/project access, Projects, boards, fixed workflow columns, and tasks with domain-owned invariants.
- Define Application ports and use cases for board/task operations and access-aware Team, Workspace, and “My Tasks” queries.
- Add Domain and Application tests for membership, visibility inheritance, restrictions, and task assignment.

### ✓ Step 2: Add persistence, identity, and Docker hosting foundation
The application can persist data through either supported database provider and run as a configured Dockerized ASP.NET Core host.

- Implement EF Core persistence in `src/DotPlanner.Infrastructure/` and keep provider selection in configuration for PostgreSQL or SQL Server.
- Add provider-appropriate migration sets and validate database initialization for both providers.
- Configure local account support and OIDC sign-in while keeping identity framework details outside the Domain.
- Create the single ASP.NET Core/Blazor host in `src/DotPlanner.Web/`, wire the Clean Architecture dependencies, and add a root `Dockerfile` plus provider configuration examples.

### ✓ Step 3: Expose secure REST workflows for applications and integrations
External clients can use versioned REST endpoints to create and read tasks under the same access rules as the UI.

- Add `/api/v1` endpoints in `src/DotPlanner.Web/` for the core Team, Workspace, Project, board, and task workflows, including task creation for a Project.
- Implement issuance, hashed storage, revocation, and validation of Team-scoped integration tokens in the Infrastructure/Web boundary.
- Route API operations through Application use cases and enforce Team, Workspace, Project, and token-scope authorization consistently.
- Add integration tests for valid, invalid, and revoked tokens, cross-Team access attempts, and access-filtered task results.

### ✓ Step 4: Build the server-rendered Blazor experience
Users can navigate Team and Workspace views, Project boards, and their accessible assigned tasks in the Blazor server-rendered UI.

- Add Blazor SSR/Interactive Server pages and components under `src/DotPlanner.Web/` for Team selection, Team/Workspace overviews, Project boards, and “My Tasks”.
- Connect UI actions to the shared Application use cases and ensure every task list uses the access-aware query path.
- Add UI-level validation for empty states, inaccessible Projects, multiple Team memberships, and local/OIDC sign-in flows.
- Verify the production Docker build and configured PostgreSQL and SQL Server startup paths.

### ✓ Step 5: Document a local database and production configuration
Provide a clear local database workflow for development/testing and explain how deployments can switch to a production database.

- Confirm the PostgreSQL Compose example starts a usable local database and document its startup and persistence behavior.
- Document production configuration for PostgreSQL and SQL Server, including provider selection, connection strings, secrets, and migration behavior.
- Validate the Compose configuration and documentation changes.