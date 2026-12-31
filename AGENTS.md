# Agent Instructions

These rules apply to the entire repository. Read this file before changing code, tests, configuration, or documentation. Follow a more specific nested `AGENTS.md` if one is added later, unless it conflicts with these repository-wide architectural invariants.

## Product and Architecture Invariants

- DotPlanner is a self-hostable .NET modular monolith: one ASP.NET Core host serves the versioned REST API and a server-rendered, Interactive Server Blazor UI.
- Preserve the dependency direction (arrows point from the referencing project to the referenced project):

  ```mermaid
  graph LR
    Web[DotPlanner.Web] --> Application[DotPlanner.Application]
    Web --> Infrastructure[DotPlanner.Infrastructure]
    Infrastructure --> Application
    Application --> Domain[DotPlanner.Domain]
  ```

  `Domain` must not reference another project. `Application` may reference only `Domain`. `Infrastructure` implements `Application` abstractions and references `Application` and `Domain`. `Web` is the composition root and may reference the other application layers; do not make `Domain` or `Application` depend on `Web` or `Infrastructure`.
- Keep both database providers supported: PostgreSQL and SQL Server. Their EF Core migrations are separate provider-specific histories and must not be treated as interchangeable.
- The hierarchy is `Organisation → Workspace → Project`. An account can belong to multiple Organisations; Organisation membership is the outer access boundary. Workspace membership grants access to contained Projects unless a Project restriction narrows access.
- Task assignment never grants visibility. The board, Project task lists, Organisation/Workspace summaries, and “My Tasks” must all apply the same access rules before returning data.
- The initial board fields and workflow columns are fixed domain rules. Do not introduce user-defined schemas or columns without an explicit product request.

## Project Boundaries and Responsibilities

| Project | Owns | Must not own |
| --- | --- | --- |
| `src/DotPlanner.Domain/` | Entities, enums, value objects, and framework-independent invariants | EF Core, ASP.NET Core, Identity, HTTP, or persistence concerns |
| `src/DotPlanner.Application/` | Commands, queries, use-case handlers, authorization decisions, and ports under `Abstractions/` | Database/provider details, HTTP types, Razor components, or framework-specific identity types |
| `src/DotPlanner.Infrastructure/` | EF Core repositories, provider configuration and migrations, Identity integration, token storage/validation, and dependency registration | UI rendering or endpoint-specific response formatting |
| `src/DotPlanner.Web/` | Host composition, HTTP endpoints and contracts, authentication pipeline, and Blazor pages/components | Domain rules, direct persistence access from UI, or duplicated access-control policy |
| `tests/DotPlanner.Domain.Tests/` | Domain invariant tests | Infrastructure-dependent behavior |
| `tests/DotPlanner.Application.Tests/` | Use-case, authorization, and query behavior tests using controlled ports | Database-provider behavior |
| `tests/DotPlanner.Infrastructure.Tests/` | Persistence/provider and infrastructure integration behavior | UI behavior |
| `tests/DotPlanner.IntegrationTests/` | End-to-end host, API, authentication, and access-policy behavior | Replacing focused unit tests for domain rules |

Keep the current project layout recognizable. Place new abstractions and handlers in the corresponding existing `Abstractions`, `Authorization`, `Commands`, or `Queries` areas. Keep provider migrations under `Persistence/Migrations/PostgreSql/` and `Persistence/Migrations/SqlServer/`. Add a new project or architectural layer only when the change genuinely needs it and its references preserve the dependency direction.

## Implementation Rules

### Domain and Application

- Put invariants in the Domain entity/value object that owns the state. Do not make a UI or endpoint the only place where valid state is enforced.
- Model use cases as Application commands/queries and handlers. Keep repository and external-service needs behind Application-owned interfaces; implement those interfaces in Infrastructure.
- Use CQRS consistently: commands represent state-changing use cases, while queries retrieve data without changing state. Keep each request and its handler focused on one use case, and place them in the existing `Commands/` or `Queries/` areas.
- Dispatch Application requests through a lightweight custom mediator owned by the Application layer; do not introduce a third-party mediator dependency. Keep mediator and handler contracts independent of the Web, Infrastructure, HTTP, and DI-container types, and avoid putting business logic in the dispatcher.
- Keep the custom mediator focused on dispatching requests to handlers. Add pipeline behaviors, notifications, or other mediator features only when a concrete use case requires them.
- Use dependency injection for application services and infrastructure ports. Prefer constructor injection; let `Web` compose Application and Infrastructure registrations, with Infrastructure registering its own implementations where appropriate. Keep Application contracts and handlers independent of DI-container types, and avoid service locators, static service access, and manually constructed service providers. Preserve the project dependency direction when adding registrations or abstractions.
- Keep validation and error translation in the layer that owns each concern: Domain enforces invariants, Application validates use-case inputs and expresses use-case outcomes, and Web maps those outcomes to HTTP responses.
- For multi-step writes, preserve atomicity through an appropriate Application-owned abstraction implemented by Infrastructure. Use concurrency checks where conflicting updates are possible; do not introduce a generic unit-of-work abstraction for handlers that do not need one.
- Keep Application handlers independent of HTTP status codes, `HttpContext`, claims principals, EF Core, and ASP.NET Identity types. Pass stable account IDs and explicit command/query data into use cases.
- Resolve Organisation, Workspace, and Project visibility in shared Application paths. Check authorization for writes as well as reads; never trust an identifier supplied by a caller merely because it was present in the route or token.
- Pass `CancellationToken` through asynchronous boundaries and repository calls. Do not swallow cancellation or turn access denial into a successful empty result unless that is the established contract for that query.

### Infrastructure and Persistence

- Keep EF Core mappings, database entities, repository implementations, and Identity adapters inside Infrastructure. Do not leak tracked EF entities or `DbContext` into Application or Web.
- Configure the selected provider through deployment configuration; fail clearly for unsupported or incomplete configuration.
- For a schema change, create and review a migration for **each** provider and update its matching model snapshot. Do not copy provider-specific SQL/types between migration sets without adapting and validating them.
- Preserve secure token handling: persist only token hashes, return a newly issued plaintext token only once, enforce revocation, and validate Organisation and permission scope on every request.
- Do not add secrets, usable token values, real connection credentials, or personal data to source, tests, logs, examples, or documentation. Use clearly marked development-only values in examples.

### Web, API, and Blazor

- Keep `Program.cs` focused on composition and middleware registration. Keep route definitions and HTTP mapping in `Endpoints/`; split route registrations or components into focused files when a file becomes difficult to navigate.
- Keep `/api/v1` as the external API boundary. Translate request/response DTOs at that boundary; do not serialize Domain entities or persistence entities directly.
- API and Blazor operations must call the same Application use cases. UI components must not inject repositories or `DbContext`, and endpoints must not implement business rules inline.
- Apply authentication, authorization, antiforgery, and integration-token permission checks consistently. A token's Organisation/scope is not a substitute for the underlying account's access to the target data.
- Keep Blazor components focused on rendering, form state, and invoking use cases. Avoid new JavaScript or client-only state unless a browser capability cannot reasonably be provided by server-side Blazor; document the reason when adding it.
- Follow [`docs/WEB_STYLE_GUIDE.md`](docs/WEB_STYLE_GUIDE.md) for all user-facing UI and CSS changes.

## C# and File Style

- Target the existing `net10.0` projects, nullable reference types, and implicit usings. Do not disable nullable analysis to work around an individual warning.
- Follow the surrounding C# conventions: four-space indentation, file-scoped namespaces, PascalCase for public types/members, and descriptive names. Keep one primary public type per file where that matches the surrounding folder.
- Prefer explicit, immutable inputs and outputs for commands/queries. Avoid broad mutable public state and avoid adding abstractions that have only one trivial call site without a clear boundary need.
- Use `async`/`await` for asynchronous I/O, propagate cancellation, and avoid `.Result`, `.Wait()`, and `async void` (except framework-required event handlers).
- Add comments only when they explain a non-obvious decision or constraint; do not narrate straightforward code.
- Keep generated files generated. Do not hand-edit migration designer files or model snapshots; make the model change and regenerate the correct provider migration(s).

## Tests and Validation

- Add or update tests alongside the layer that owns the behavior. Cover allowed and denied access, cross-Organisation boundaries, workspace inheritance and Project restrictions, and edge cases for any changed authorization path.
- Test handler behavior in Application tests; when mediator dispatch or handler registration changes, add focused coverage for dispatch/registration as well. Keep HTTP mapping and authorization-pipeline coverage in Web/integration tests.
- For API/authentication changes, include integration coverage for unauthorized and forbidden/not-found behavior, token permissions, revocation, and access-filtered results as applicable.
- Run focused tests first, then the full suite for non-trivial behavior changes:

  ```sh
  dotnet test DotPlanner.slnx
  dotnet build DotPlanner.slnx --configuration Release
  ```

- For migration or provider-configuration changes, validate both provider-specific migration sets and startup/configuration paths. For deployment changes, validate both Compose examples. Run a Docker image build when Docker is available; report clearly if the local daemon prevents it.
- For documentation-only changes, review links, commands, and Markdown formatting; do not run the application or full test suite without a reason.
- Do not weaken, skip, delete, or disable a failing test to make validation pass. Treat failures as regressions to investigate and fix.

## Change Discipline

- Make the smallest coherent change that satisfies the request. Do not reformat or restructure unrelated files.
- Preserve unrelated user changes and untracked files. Never use destructive Git cleanup or rollback commands to resolve conflicts.
- Update the README or relevant docs when behavior, configuration, API contracts, deployment, or contributor expectations change.
- Before finishing, inspect the final diff for accidental files, secrets, broken links, and whitespace errors; report tests and any unverified environment-dependent behavior accurately.