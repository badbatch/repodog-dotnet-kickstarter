# Repodog .NET Kickstarter

An opinionated ASP.NET Core API starter with Identity authentication, roles/policies, feature management, MediatR, FluentValidation, SQL Server, structured logging and integration tests. It works with [repodog-nextjs-kickstarter](https://github.com/badbatch/repodog-nextjs-kickstarter) through a shared endpoint contract, and can serve another frontend implementing that contract.

## Install

Install the .NET SDK from `.tool-versions` with [mise](https://mise.jdx.dev/getting-started.html). Docker is needed for local SQL Server and the integration-test database containers.

```sh
mise install
dotnet tool restore
dotnet restore Kickstarter.sln
cp .env.example .env
```

The local Docker setup includes SQL Server for application data and Mailpit for viewing development emails. It also offers an optional log-viewing stack: an OpenTelemetry collector forwards API logs to Loki for storage, and Grafana provides a browser interface for searching them. Those three logging services only start when you enable the `observability` profile; the API logs to the console without them.

Configure `.env` before starting Compose:

- `MSSQL_SA_PASSWORD`: the SQL Server administrator password.
- `GRAFANA_ADMIN_PASSWORD`: the password for Grafana's local administrator account. The current Compose file requires this value even when the optional logging services are disabled, because variable interpolation happens before profile selection. Setting it does not start Grafana.
- Optionally set `BOOTSTRAP_USER_EMAIL` and `BOOTSTRAP_USER_PASSWORD` to seed a privileged example account.

Do not copy credentials into application source. See [Logging and observability](#logging-and-observability) for how to start and use the optional logging services.

## Run

```sh
docker compose up --build
```

| Service                            | Local address                           |
| ---------------------------------- | --------------------------------------- |
| API                                | <http://localhost:8080>                 |
| Swagger UI, Development only       | <http://localhost:8080/swagger>         |
| OpenAPI document, Development only | <http://localhost:8080/openapi/v1.json> |
| Mailpit email inbox                | <http://localhost:8025>                 |

Compose configures the API to connect to SQL Server through `db` and SMTP through `mailpit`. SQL state is retained in the named volume; `docker compose down` stops services without deleting that state.

To run the API outside Docker, make SQL Server available, set `ConnectionStrings__ApplicationDb`, and run:

```sh
ASPNETCORE_ENVIRONMENT=Development \
ASPNETCORE_URLS=http://localhost:8080 \
dotnet run --project src/Kickstarter.Api
```

These environment values select the Development host and the same port used by Compose. The host-run process uses its own environment configuration, not the Compose service settings. Host-run SMTP defaults to `localhost:1025`; configure a reachable SMTP relay when testing account recovery.

## Test and validate

```sh
dotnet csharpier check .
dotnet build Kickstarter.sln --configuration Release --no-restore --warnaserror
dotnet test Kickstarter.sln --configuration Release --no-build --settings Coverage.runsettings
```

The integration tests start disposable SQL Server containers through Testcontainers and require Docker. Fixtures use `WebApplicationFactory`, test data builders, fake time and captured email services. Scenarios cover registration/login, refresh, validation, health, password recovery, roles/policies and access changes after refresh. New tests follow Given/When/Then naming and Arrange/Act/Assert sections.

For the full browser-to-API path, place the Next.js starter beside this repository and run `pnpm test:e2e:docker` there. It builds both apps, provisions disposable accounts/database state and runs Playwright, then removes the stack.

## Structure and coding patterns

| Project                              | Responsibility                                                                                                  |
| ------------------------------------ | --------------------------------------------------------------------------------------------------------------- |
| `src/Kickstarter.Api`                | HTTP contracts at the transport boundary, controllers, authorization, startup and middleware.                   |
| `src/Kickstarter.Application`        | Request/response DTOs, commands, queries, handlers, validation, repository/service interfaces and result types. |
| `src/Kickstarter.Domain`             | Domain entities; initially the Identity application user.                                                       |
| `src/Kickstarter.Infrastructure`     | EF Core persistence, Identity operations and SMTP implementations.                                              |
| `tests/Kickstarter.TestCommon`       | Shared application/database fixtures, builders and test support.                                                |
| `tests/Kickstarter.IntegrationTests` | HTTP/database/auth integration scenarios.                                                                       |

Within `src/Kickstarter.Application`, code is organized into:

- `Features/<Feature>/Commands/`, `Features/<Feature>/Queries/` and `Features/<Feature>/Handlers/` for application operations.
- `Contracts/<Feature>/` for HTTP request and response contracts.
- `Validation/<Feature>/` for request validators.

Persistence and service implementations live in `src/Kickstarter.Infrastructure`. Controllers validate HTTP requests, dispatch application commands or queries through MediatR, and map the results back to HTTP responses.

Keep cancellation asynchronous and propagate cancellation tokens where supported. Prefer injected `TimeProvider` for time-dependent behavior so tests can control time. Central package versions live in `Directory.Packages.props`; nullable reference types and Roslynator are configured centrally. CSharpier supplies consistent formatting.

## Authentication and account recovery

The starter uses ASP.NET Core Identity backed by SQL Server, with unique email addresses and bearer authentication through the default account access handler. Account confirmation is not required by the current configuration.

| Endpoint                            | Behavior                                                                                      |
| ----------------------------------- | --------------------------------------------------------------------------------------------- |
| `POST /api/v1/auth/register`        | Accepts `email`, `password` and optional `userName`; creates an ordinary account.             |
| `POST /api/v1/auth/login`           | Accepts credentials; returns `tokenType`, `accessToken`, `expiresIn` and `refreshToken`.      |
| `POST /api/v1/auth/refresh`         | Accepts `refreshToken`; returns replacement tokens.                                           |
| `GET /api/v1/users/me`              | Returns identity, roles and satisfied resource-independent policies.                          |
| `POST /api/v1/auth/forgot-password` | Starts recovery; valid email-shaped requests return 204 without disclosing account existence. |
| `POST /api/v1/auth/reset-password`  | Accepts `email`, `token` and `newPassword` to complete recovery.                              |

Register and sign in separately. In Swagger, call login, copy the access token into the Bearer authorization control and try `/api/v1/users/me` or `/api/v1/example`. Other clients send `Authorization: Bearer <access-token>`. Identity's access/refresh tokens are opaque protected tokens, not JWTs.

Identity issues and validates bearer tokens. [AccountAccessAuthenticationHandler](src/Kickstarter.Api/Authorization/AccountAccessAuthenticationHandler.cs) delegates to Identity and checks the security stamp and account status against the database on each authenticated request. Refresh also checks both before issuing replacement tokens. Roles in existing access tokens are snapshots: editing an account's role does not immediately revoke already-issued tokens. There is no separate bearer-token revocation endpoint. Preserve Data Protection keys when deployment instances must continue accepting the same protected tokens.

Password-reset tokens expire after one hour. In Compose, set `ACCOUNT_RECOVERY_PASSWORD_RESET_URL` in `.env` to your frontend reset page. The default is `http://localhost:3000/reset-password`. `AccountRecovery:PasswordResetUrl` controls the frontend link in the email. SMTP settings live under `Email`: host, port, TLS, credentials and sender identity. Local Compose captures emails in Mailpit. The API provides recovery endpoints and email delivery; implementing a reset-password page belongs to the consuming frontend.

## Roles and authorization policies

[AuthorizationPolicies.cs](src/Kickstarter.Api/Authorization/AuthorizationPolicies.cs) defines the `ExampleAccess` policy, requiring authentication and the `ExampleUser` role. [ExampleController.cs](src/Kickstarter.Api/Controllers/ExampleController.cs) demonstrates both access levels:

- `GET /api/v1/example` requires an authenticated account.
- `GET /api/v1/example/restricted` additionally requires `ExampleAccess`.

Use `[Authorize]` for authentication and `[Authorize(Policy = AuthorizationPolicies.ExampleAccess)]` for a named policy. Add new policies through `AuthorizationPolicies.Configure`; let policies express the role/claim requirements rather than introducing a separate permissions vocabulary.

`CurrentUserResponseFactory` evaluates the explicit `CurrentUserPolicies` allowlist with `IAuthorizationService`. `/users/me` returns `id`, `userName`, `email`, `roles` and satisfied `policies`. Only put resource-independent policies in that allowlist; resource-specific authorization still belongs on the operation being performed.

Registration accepts optional `firstName` and `lastName` fields. The API returns these fields on registration and in the current-user response.

The startup bootstrapper ensures the `ExampleUser` role exists. When both `BootstrapUser:Email` and `BootstrapUser:Password` are configured, it creates the account if needed and assigns that role. Compose maps `BOOTSTRAP_USER_EMAIL` / `BOOTSTRAP_USER_PASSWORD` into those settings. Public registration never grants the role, and leaving both bootstrap values blank creates no example account.

## Entity change history

The EF Core interceptor records one row in `EntityChangeHistory` per audited field. Rows written by the same `SaveChanges` share a `ChangeSetId`. Each row records the entity type, JSON key, operation, field name, before and after values as JSON, UTC timestamp, and the authenticated actor ID when available. An insert has no old side and a delete has no new side.

Implement `IHasChangeHistory` on an entity and call `TrackChangeHistory()` on each permitted scalar property in its EF configuration. `ApplicationUser` tracks access status, first name, and last name. Only allowlist fields whose values are appropriate to retain in history.

```csharp
builder.Property(user => user.AccessStatus).TrackChangeHistory();
```

Use tracked entities loaded from the database for before values. Audited keys must be assigned before saving, as with client-generated GUIDs. History participates in the same transaction as the entity changes. Bulk SQL and EF operations such as `ExecuteUpdate` bypass `SaveChanges` and its interceptor.

For an existing database, add the table and indexes defined in [EntityChangeHistoryConfiguration](src/Kickstarter.Infrastructure/Data/Configurations/EntityChangeHistoryConfiguration.cs) before running the updated API. Local startup creates the full schema for a fresh database.

## Customer access

The [admin controller](src/Kickstarter.Api/Controllers/AdminCustomerAccessController.cs) requires the `AdminAccess` policy. Sign in as an administrator and supply the bearer token on each request.

1. Find the customer with `GET /api/v1/admin/users?search=alex&accessStatus=active&page=1&pageSize=25`. Search accepts email, username or account ID. Omit the status filter to include blocked accounts.
2. Read `GET /api/v1/admin/users/{id}` for the latest access decision and `access.version`. The list omits internal reasons.
3. Send a JSON body like the following to `POST /api/v1/admin/users/{id}/block`. Replace the example version with the value from step 2.

```json
{
  "version": "97854e66-2c4c-45ae-89b2-420116f65cf5",
  "reason": "Account holder requested a temporary block"
}
```

Use `POST /api/v1/admin/users/{id}/restore` with the latest version and a new reason to restore access. Both operations require a nonblank reason of up to 1,000 characters. Changing your own access or another administrator’s access returns 403. Unknown accounts return 404. A stale version or repeated decision returns 409. Review the latest record before trying again.

`GET /api/v1/admin/users/{id}/access-history?page=1&pageSize=25` returns changes newest first, including both statuses, the administrator ID, UTC timestamp and internal reason. Both paginated endpoints accept page sizes from 1 to 100.

Blocking prevents sign-in and invalidates existing access and refresh tokens. Restoring access requires a fresh sign-in. Password recovery does not lift a block. Each change saves the account, history entry and queued notification together. The worker sends a [blocked](src/Kickstarter.Infrastructure/Templates/Emails/CustomerAccessBlocked) or [restored](src/Kickstarter.Infrastructure/Templates/Emails/CustomerAccessRestored) email without the private reason. The notification delivery ID matches the history entry ID.

Existing databases need a schema update before deployment. Add `AspNetUsers.AccessStatus` (active is 0), a distinct `AspNetUsers.AccessVersion` GUID for each account, the status index and the `CustomerAccessChanges` table with its indexes and customer foreign key. Allow null `Notifications.ConversationId` for access emails and ensure the discriminator supports `CustomerAccess`. See the [EF configurations](src/Kickstarter.Infrastructure/Data/Configurations). Startup only creates the schema for an empty database.

## Feature management

`Microsoft.FeatureManagement.AspNetCore` is registered with `AddFeatureManagement()` in [Program.cs](src/Kickstarter.Api/Program.cs). Flags are read from the `FeatureManagement` configuration section:

```json
{
  "FeatureManagement": {
    "ExampleFeature": false
  }
}
```

Inject `IFeatureManager` into the controller or service that makes the feature decision, then evaluate it asynchronously:

```csharp
var isEnabled = await featureManager.IsEnabledAsync("ExampleFeature");
```

Use the result to choose the supported behavior or return an appropriate unavailable response. Add feature filters when a plain boolean is insufficient. The included `ExampleFeature` is configuration scaffolding: no current endpoint consumes it, so setting it alone does not change the example routes.

Backend feature flags and the Next.js `@next-box/feature-flags` configuration are separate. Their concepts align, but this starter does not synchronize them or expose a flag endpoint. Always enforce authorization independently of feature visibility in a frontend.

## MediatR and application results

MediatR scans the Application assembly for request handlers. A command represents an action; a query represents a read. For example, registration declares an `IRequest<ApplicationResult<UserResponse>>`, and `RegisterUserHandler` implements its matching `IRequestHandler`.

The controller dispatches through the mediator:

```csharp
var result = await mediator.Send(
    new RegisterUserCommand(request.Email, request.Password, request.UserName),
    cancellationToken
);

```

Handlers perform application work through interfaces implemented by Infrastructure and return ApplicationResult<T> outcomes that controllers map to typed HTTP responses using ApiControllerBase; follow the user and health features for this pattern, while ExampleController demonstrates authorization directly without MediatR.

FluentValidation validators are discovered from the Application assembly. Controllers explicitly call `ValidateAsync` before sending requests through MediatR. Validation is not an automatically installed mediator pipeline, so adding a validator alone does not execute it for a new endpoint. Add the validator dependency and validation call, then write integration cases for invalid input and expected HTTP results.

## Customer conversations

A conversation groups messages between a signed-in customer and support. The [customer controller](src/Kickstarter.Api/Controllers/ConversationsController.cs) limits access to the account that opened the conversation. The [admin controller](src/Kickstarter.Api/Controllers/AdminConversationsController.cs) requires the reusable `AdminAccess` policy, which checks authentication and the `Admin` role. The configured bootstrap account receives that role. Clients can check for `AdminAccess` in the policies returned by `GET /api/v1/users/me`.

Start a conversation with `POST /api/v1/conversations/contact` or `POST /api/v1/conversations/bug-reports`. Both return a conversation ID. For example, send the following JSON with a customer bearer token.

```json
{
  "email": "customer@example.test",
  "subject": "Sign-in issue",
  "body": "I cannot sign in on my second device.",
  "metadata": { "requestId": "frontend-request-42", "correlationId": "bff-correlation-7" }
}
```

The optional diagnostic IDs are limited to 256 characters each and appear in the admin list. The authenticated identity determines ownership. The submitted email is stored for reference.

| Action | Customer route | Admin route |
| --- | --- | --- |
| List conversations | `GET /api/v1/conversations` | `GET /api/v1/admin/conversations` |
| Read a thread | `GET /api/v1/conversations/{id}` | `GET /api/v1/admin/conversations/{id}` |
| Send a message | `POST /api/v1/conversations/{id}/messages` | `POST /api/v1/admin/conversations/{id}/messages` |
| Mark resolved | Admin only | `POST /api/v1/admin/conversations/{id}/resolve` |

Lists show the most recently active conversations first. Both accept `page` and `pageSize`. Admins can filter with `?status=open`, `?status=awaitingCustomer` or `?status=resolved`.

Read the conversation to get its current `version`. Send `{"body":"Can you try again?","version":"<current version>"}` to add a message, or `{"version":"<current version>"}` to resolve it. Reload the thread after a 409 conflict. A customer message reopens a resolved conversation.

An admin reply changes the status to `awaitingCustomer`. The API saves the reply and queues an email to the customer's account address together. The email omits the message text. The starter supplies the API only. The consuming application supplies the inbox and admin interface.

### Notification delivery

`notificationQueued` replaces `notificationSent` in message receipts. A value of `true` confirms queueing. Customer replies and resolutions return null. Simulated admin replies return false and record a simulated attempt.

Read `GET /api/v1/admin/conversations/{id}` to see `notifications`. Each reply has a separate `deliveryId`. Attempts include their number, status, timestamps and requesting admin ID. Customer responses omit these details. The [worker](src/Kickstarter.Infrastructure/Notifications/NotificationWorker.cs) runs every three seconds and processes up to 25 pending attempts per batch. The processor claims each attempt before sending. A sent status means the SMTP server accepted the email.

For a failed attempt, use its latest attempt number to retry without resending the conversation message. For example, retry attempt 1 with an authenticated admin request.

```http
POST /api/v1/admin/conversations/{id}/notifications/{deliveryId}/1/retry
```

A stale or ineligible retry returns 409. Refresh the conversation before trying again. A timeout or interrupted delivery may leave the outcome uncertain. Check the mail provider before retrying to avoid a duplicate email. Retries use the current account address.

### Templates

Edit the [embedded Scriban templates](src/Kickstarter.Infrastructure/Templates) and rebuild to change the wording. [NewSupportMessage](src/Kickstarter.Infrastructure/Templates/Emails/NewSupportMessage) uses an HTML body with escaped name fields. [PasswordReset](src/Kickstarter.Infrastructure/Templates/Emails/PasswordReset) uses plain text and sends immediately so the reset token never enters the queue. [ConversationFactory](src/Kickstarter.Application/Features/Conversations/ConversationFactory.cs) provides an application-level example for creating a system-authored support thread. This example does not expose a public endpoint or automatically start threads.

For another queued email, add a template identifier, a subject and an HTML body, then queue the notification in the same scope as the change that triggers it. See [ConversationHandler](src/Kickstarter.Application/Features/Conversations/ConversationHandler.cs) and [NotificationIntegrationTests](tests/Kickstarter.IntegrationTests/NotificationIntegrationTests.cs). The queue stores the template identifier and greeting data. A retry uses the currently deployed template.

## Persistence and configuration

`ApplicationDbContext` extends Identity's EF Core context for the application user, GUID keys and Identity roles. SQL Server is configured through `ConnectionStrings:ApplicationDb`. Add entities and EF configuration in the appropriate Domain/Infrastructure locations and register new repository implementations through dependency injection.

Startup currently calls `EnsureCreatedAsync` to initialize an empty database. It does not apply schema migrations to an existing database. Before upgrading an existing installation, add the `Notifications` table and indexes defined by the EF model, add `ConversationMessages.IsSystem` with false for historical rows and widen `Conversations.Email` to 256 characters. The conversation API replaces the previous `/messages` routes. Existing deployments must update their clients and migrate stored submissions into `Conversations` and `ConversationMessages` before switching over. Each original submission becomes the first message in its conversation. Preserve ownership and diagnostic IDs when migrating. Existing Identity databases need nullable `FirstName` and `LastName` columns on `AspNetUsers` before running this version. Introduce an EF migrations/baseline workflow and change startup initialization before evolving a persisted deployment's schema.

Configuration uses standard ASP.NET Core sources, including `appsettings.json`, environment-specific settings and environment overrides. Double underscores express nesting:

```dotenv
ConnectionStrings__ApplicationDb=your-connection-string
AccountRecovery__PasswordResetUrl=http://localhost:3000/reset-password
Observability__OtlpEndpoint=http://localhost:4318
FeatureManagement__ExampleFeature=true
```

SMTP and account recovery settings are bound to options types. Use separate environment configuration for infrastructure addresses and secrets rather than hard-coding them in handlers.

## HTTP contracts, OpenAPI and errors

API controllers use explicit URL-segment versioning under `/api/v1/...`; no unversioned controller aliases are provided. Swagger UI and `/openapi/v1.json` are available in Development. Named route operations become predictable generated-client method names, so preserve those names when changing implementation details.

DTOs and typed controller results describe the contract. JSON enums are serialized as camelCase strings rather than numeric values. Validation/application results are mapped by the API base controller. The exception middleware also maps missing resources to 404, argument errors to 400 and invalid-operation/database conflicts to 409; database conflicts return a generic message.

`GET /health` is a process check and `GET /health/database` tests database connectivity. These routes are version-neutral and outside the versioned Swagger document.


## Integration test API client

Derive from `BaseTest<TClient>` with `static client => new Api.KickstarterApiClient(client)`. The generated types live in `Kickstarter.IntegrationTests.Api`, so tests in `Kickstarter.IntegrationTests` can reference them without an alias. Use `ApiClient` for requests and `Api` for generated types such as `Api.SendConversationMessageRequest`. The fixture creates the client on first use and reuses it for the test instance. Both clients share the in-process server and authentication. Use `TestClient` for direct HTTP assertions on status codes, headers or problem details.

After changing the API contract, start the Development API and regenerate the versioned C# client with the pinned [NSwag CLI](https://github.com/RicoSuter/NSwag/wiki/CommandLine).

```bash
dotnet tool restore
bash tests/Kickstarter.IntegrationTests/ApiClient/generate.sh
```

The script defaults to `http://localhost:8080/openapi/v1.json` and accepts another URL or a saved OpenAPI document as its first argument. Test builds compile the generated source directly.

## Image upload example

The optional [image upload sample](samples/ImageUpload.Example) runs a separate local API. It validates multipart JPEG, PNG and WebP uploads up to 5 MiB and 40 megapixels, saves files in a private Azurite container, and generates WebP thumbnails with Magick.NET. Thumbnails fit within 320 × 320 pixels without enlarging smaller images.

From the repository root, start Azurite and the sample:

```sh
docker compose -f samples/ImageUpload.Example/compose.yaml up -d
dotnet run --project samples/ImageUpload.Example -- --urls http://127.0.0.1:5080
```

Upload an image from another terminal:

```sh
curl --fail-with-body -F 'file=@photo.jpg;type=image/jpeg' http://127.0.0.1:5080/images
```

The response gives you `imageUrl` and `thumbnailUrl`. GET either path against the sample API address or use it in an image tag. The sample is for local development and accepts loopback requests. Add authentication and authorization before exposing upload or retrieval in a deployed application.

## Simulation

[Simulation](src/Simulation) runs typed journeys built from dependency-injected operations. Journeys can publish results for later journeys, use a seeded random source, and repeat with a zero-based attempt index. Use the manual clock when scenario operations need to advance business time.

Run the [in-memory example](samples/Simulation.Example/Program.cs), the isolated engine unit tests, or the database-free execution integration tests.

```sh
dotnet run --project samples/Simulation.Example
dotnet test tests/Simulation.UnitTests
dotnet test tests/Kickstarter.IntegrationTests --filter FullyQualifiedName~SimulationExecutionTests
```

The [conversation simulation](tests/Kickstarter.IntegrationTests/ConversationSimulationIntegrationTests.cs) runs contact and bug-report journeys against the API using SQL Server in Docker. A customer starts a thread, support replies and resolves it, and the customer follows up to reopen it. The scenario registers a [mock notification service](tests/Kickstarter.IntegrationTests/Setup/MockNotificationService.cs) in the API test host and verifies the message history and simulated delivery without contacting SMTP.

```sh
dotnet test tests/Kickstarter.IntegrationTests --filter FullyQualifiedName~GivenConversationSimulation
```

## Logging and observability

Serilog reads configured levels, enriches from log context, writes to the console and records HTTP request completion. [RequestLogContextMiddleware.cs](src/Kickstarter.Api/Startup/RequestLogContextMiddleware.cs) adds:

| Input                                    | Log property                                                     |
| ---------------------------------------- | ---------------------------------------------------------------- |
| `X-Correlation-Id`                       | `CorrelationId`, falling back to the ASP.NET request identifier. |
| `X-Request-Id`                           | `ExternalRequestId`, when supplied.                              |
| `X-Feature` or `feature` query parameter | `Feature`, when supplied.                                        |
| Configured route-value names             | Named fields such as `Version` and `Id`.                         |

Identifiers are bounded and checked before entering the log scope. Add useful route keys through `RequestLogging:RouteValueProperties`. `Feature` is a log label, not a feature-management toggle.

The API logs at warning level by default and keeps informational logs from application namespaces. Loki, Grafana and the OpenTelemetry Collector log warnings and errors, and Mailpit logs errors only.

Console logging is enabled without any additional services. For a searchable local log history, the optional Compose `observability` profile adds:

- **OpenTelemetry collector**: receives API logs over OTLP and forwards them to Loki.
- **Loki**: stores the logs.
- **Grafana**: provides the browser interface for exploring the logs, with the Loki data source already configured.

To enable it, set these values in `.env`:

```dotenv
OTLP_ENDPOINT=http://otel-collector:4318
GRAFANA_ADMIN_USER=admin
GRAFANA_ADMIN_PASSWORD=your-local-grafana-password
```

Then start the application and logging services together:

```sh
docker compose --profile observability up --build
```

Open Grafana at <http://localhost:3001> and sign in with `GRAFANA_ADMIN_USER` and `GRAFANA_ADMIN_PASSWORD`. Make an API request, then open Grafana's Explore view and select the provisioned **Loki** data source to find its logs. The collector and Loki run within Compose; the API sends logs to the collector's service address, not Grafana's browser address.

Compose maps `OTLP_ENDPOINT` into the API's `Observability:OtlpEndpoint` setting, which enables the OpenTelemetry log sink. Leave `OTLP_ENDPOINT` empty for console-only logging with the default `docker compose up --build` command. This wiring exports logs; it does not install a complete tracing/metrics instrumentation pipeline.

## Integration with the Next.js kickstarter

The frontend uses generated clients from this API's OpenAPI document. Its credentials provider signs in here, then calls `/api/v1/users/me`. NextAuth stores API credentials in an encrypted HttpOnly session cookie and exposes only the public identity/access information to browser JavaScript. Authenticated Next.js BFF handlers attach the bearer token when forwarding requests here.

Set the frontend's `KICKSTARTER_SERVER__API__BASE_URL` to the reachable API address. For development against Compose, that is normally `http://localhost:8080`; inside the paired E2E stack, the API service address is `http://api:8080`. The browser only needs the Next.js BFF URL, normally `/api`.

After changing a backend contract, export `/openapi/v1.json` into the frontend's root `openapi.json` and run `pnpm generate` there. For policy changes, keep the API policy definition, current-user policy allowlist and frontend policy constant aligned. The API is the authority for access; UI/BFF checks provide earlier feedback and do not replace backend enforcement.

The BFF sends request and correlation IDs for structured logging. A session correlation ID groups activity while each browser request has its own request ID. A refreshed API identity also updates frontend roles/policies through `/users/me`.

## Stubbing downstream HTTP services

Add `IClassFixture<DownstreamServiceFixture>` to an integration test class and inject the fixture through its constructor. Point the downstream client at the fixture’s `BaseAddress`, call `ResetAsync` before arranging each test, and use `StubAsync` to register a method, path, status code and optional JSON response. The fixture starts its own WireMock container through Docker.

## GitHub Actions

The PR workflow checks formatting, builds with warnings treated as errors and runs .NET tests/coverage. It then calls the reusable E2E workflow in the Next.js repository. The caller's merge commit is paired with the same source branch in the counterpart when present; otherwise `E2E_APP_FALLBACK_REF` selects the frontend fallback, or its default branch is discovered. Resolved commit SHAs are used for checkout.

Configure `CROSS_REPO_READ_TOKEN` with read-only Contents access to both repositories and allow reusable-workflow access from this repository. The frontend workflow must exist on the ref specified by the caller. Fork PRs do not receive repository secrets. Test reports and browser reports are uploaded as artifacts.

## Creating another application

[.repodog-bootstrap.json](.repodog-bootstrap.json) describes the project/namespace replacements and optional pairing used by Repodog's app generator. A supplied counterpart retains cross-repository E2E integration; an omitted counterpart generates a backend with independent validation, ready to serve a frontend of your choice. Neither mode automatically creates commits or publishes GitHub repositories.

### What the manifest does

[.repodog-bootstrap.json](.repodog-bootstrap.json) is the recipe used by `repodog new app` to turn this repository into a named application. The application does not read it at runtime. Maintain it alongside the starter's source files: changing a filename, namespace, workflow or text used by a replacement can require a manifest change too.

The generator downloads the configured GitHub revision, reads the manifest, prepares the application in a temporary directory and copies the completed result to a new destination. It omits the source `.git` directory and the manifest itself. The generated `.repodog-origin.json` records `repository`, requested `ref` and resolved `commit`. No dependency installation, Git initialization, commits or GitHub repository creation happen as part of materialization.

### Generate from this starter

```sh
repodog new app dotnet
```

Answer the application name, description and GitHub owner prompts. Supply the counterpart repository name to keep the paired setup, or leave it blank for independent validation. The CLI also supports configuration defaults and question overrides.

The default source is this starter's GitHub repository at `main`. To test a published branch, tag or commit containing manifest edits, set the source in a project or global `.repodogrc`:

```json
{
  "appBootstraps": {
    "dotnet": {
      "repository": "badbatch/repodog-dotnet-kickstarter",
      "ref": "your-template-branch"
    }
  }
}
```

Replace `your-template-branch` with an existing branch, tag or commit ref. Editing a local starter checkout does not change what the CLI downloads from GitHub. Use a revision containing your changes when testing through the command, and use the CLI's fixture tests for local generator development. Existing generated applications are not updated automatically.

### Manifest fields

| Field          | Required | Meaning                                                                                                                    |
| -------------- | -------- | -------------------------------------------------------------------------------------------------------------------------- |
| `version`      | Yes      | Manifest format version. Currently `1`; this is not the application/package version.                                       |
| `files`        | Yes      | Exact UTF-8 file paths to process with the normal replacements. This is not a list of all files to copy.                   |
| `replacements` | Yes      | Ordered `{ "from": "literal source text", "to": "replacement template" }` rules applied to each listed file.               |
| `renamePaths`  | Yes      | Ordered `{ "from": "old/path", "to": "new/path/template" }` rules for files or directories.                                |
| `exclude`      | Yes      | Exact file or directory paths omitted from the generated application. Excluding a directory also excludes its descendants. |
| `whenMissing`  | No       | A map from variable name to additional exclusions and file-specific replacements, used when that value is absent or blank. |

Arrays can be empty. Paths are relative to the starter root and are literal paths, not glob patterns. Files not listed in `files` are still copied unless excluded; their contents are unchanged unless targeted by a conditional file replacement. Keep binary assets out of `files`.

### Variables and replacement syntax

The application generator supplies these values:

| Variable                | Source or default                                                                                                       |
| ----------------------- | ----------------------------------------------------------------------------------------------------------------------- |
| `name`                  | Application repository/folder name, such as `my-app-ui`.                                                                |
| `description`           | The description answer, when supplied.                                                                                  |
| `owner`                 | GitHub owner answer.                                                                                                    |
| `repository`            | Derived `owner/name`.                                                                                                   |
| `counterpartRepository` | Optional other repository name; blank means standalone generation.                                                      |
| `counterpartPath`       | Derived `../counterpartRepository`, or an empty string when standalone.                                                 |
| `namespace`             | Explicit value or PascalCase `name`, such as `MyAppUi`.                                                                 |
| `configPrefix`          | Explicit value or uppercase `name` with hyphens changed to underscores and a trailing underscore, such as `MY_APP_UI_`. |

The existing Repodog `templateVariables` and `questionOverrides` configuration can provide defaults or additional answers. Custom values remain available to replacement templates. Definitions are selected under `new.app.nextjs` or `new.app.dotnet`, with an optional custom type path for more specific configuration.

Use `{{name}}` for a literal value. Use `{{description|json}}` when replacing an entire JSON string value: the generator adds quotes and escapes embedded quotes/newlines correctly. For example:

```json
{
  "from": "\"Starter description\"",
  "to": "{{description|json}}"
}
```

Do not surround `{{description|json}}` with another pair of JSON quotes in the generated content. Templates can reference variables, but they cannot execute JavaScript or shell commands. `from` is always literal text, not a regex. All occurrences are replaced, and rules run in array order; a later rule can match text produced by an earlier one.

### .NET example

This reduced example illustrates project and namespace replacement. It is not a replacement for this repository's complete manifest:

```json
{
  "version": 1,
  "files": ["Starter.sln", "src/Starter.Api/Starter.Api.csproj"],
  "replacements": [{ "from": "Starter", "to": "{{namespace}}" }],
  "renamePaths": [
    {
      "from": "src/Starter.Api/Starter.Api.csproj",
      "to": "src/Starter.Api/{{namespace}}.Api.csproj"
    },
    { "from": "src/Starter.Api", "to": "src/{{namespace}}.Api" },
    { "from": "Starter.sln", "to": "{{namespace}}.sln" }
  ],
  "exclude": []
}
```

The real recipe includes all relevant C# namespaces, project references, solution entries, test projects, Docker paths and CI commands. When adding a project or a file containing the starter namespace, update both content rules and path renames where necessary. Renaming the `.csproj` before its parent directory keeps subsequent source paths valid.

### Optional counterpart configuration

A `whenMissing` entry contains both an `exclude` array and a `fileReplacements` array. Each file replacement has `file`, `from` and `to` fields:

```json
{
  "whenMissing": {
    "counterpartRepository": {
      "exclude": ["paired-example.txt"],
      "fileReplacements": [
        {
          "file": "README.md",
          "from": "Use the paired example.",
          "to": "Configure your own compatible backend or frontend."
        }
      ]
    }
  }
}
```

This fragment illustrates the shape; use paths and text that actually exist in the starter. A provided counterpart leaves these omission rules inactive. A missing, empty or whitespace-only value activates them. Conditional replacements target their named file directly, even when it is not listed in `files`.

In this starter, `counterpartRepository` controls the paired E2E configuration and related documentation. Omitting it keeps the application's own validation workflow and removes cross-repository E2E dependencies. The Next.js application still expects the documented authentication/API contract; an independently hosted or non-.NET backend can implement it.

### Generation order

1. Read and validate the version-1 manifest.
2. Select applicable `whenMissing` entries and validate exclusion paths.
3. Copy the source, omitting `.git`, the manifest and all applicable exclusions; reject symbolic links.
4. Apply conditional `fileReplacements` to the copied files.
5. Apply normal `replacements` to the remaining files listed in `files`.
6. Apply `renamePaths` in order, then write `.repodog-origin.json`.
7. Copy into a new destination. An existing destination is refused; a partially created destination is removed on failure. Temporary files are cleaned up.

Paths used by replacement and rename operations must stay inside the application directory. Reference original filenames in `files` and conditional replacements because renaming happens afterwards. Rename child files before their parent directories. Do not leave rules targeting files removed by an exclusion.

### Editing and verifying the manifest

Manual edits are expected. They affect future generations from that GitHub revision, not applications already created. Commit and publish a verified manifest change together with the starter change it supports.

When changing the starter:

1. Add a text file to `files` if its contents need customization; leave ordinary copied files and binary assets out.
2. Update literal `from` text and original paths when renaming or rewriting starter files.
3. Keep `renamePaths` ordered from child files to parent directories.
4. Review `whenMissing`, especially workflow, package-script and README replacements, for both standalone and paired output.
5. Generate into fresh temporary destinations with a different name/owner/prefix/namespace. Exercise both a supplied and an omitted counterpart.
6. Inspect generated metadata, links, workflows and configuration, then run the generated application's install, build, validation and relevant E2E commands.

A missing file, invalid manifest, unresolved variable used by a replacement, unsafe path or symbolic link causes generation to fail. However, a valid literal `from` value that no longer appears in a file currently matches nothing silently. Runtime validation checks the structure and path rules; it cannot prove the resulting application is correct. Keep tests for generation behavior and verify actual generated applications after editing the recipe.

### Implementation and type definitions

The manifest contract belongs to the Repodog CLI. In the `repodog` repository:

- `cli/new/src/app/types.ts` defines `BootstrapManifest`, `BootstrapReplacement`, `BootstrapFileReplacement` and `BootstrapOmission`.
- `cli/new/src/app/generateApp.ts` collects answers, resolves variables, downloads the source and calls the materializer.
- `cli/new/src/app/getValidAppVariablesOrThrow.ts` resolves and validates application variable values.
- `cli/new/src/app/materializeApp/materializeApp.ts` coordinates generation; adjacent files implement copying, replacements, renaming and destination cleanup.
- `cli/new/src/app/materializeApp/loadValidBootstrapManifestOrThrow.ts` performs runtime manifest validation.

There is currently no published JSON Schema or `$schema` binding for editor completion. TypeScript definitions are checked when building the CLI; JSON files are checked by the CLI's runtime validator when generating an application. A syntactically valid JSON edit is not, by itself, evidence that a recipe will generate a working app.

## Changelog

Check out the [features, fixes and more](CHANGELOG.md).

## License

Repodog .NET Kickstarter is [MIT Licensed](LICENSE).
