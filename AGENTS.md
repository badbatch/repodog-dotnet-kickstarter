# Repository guidance for Codex

- Follow the repository-root `.editorconfig`, `Directory.Build.props`, and `Directory.Packages.props` settings.
- Build with the .NET SDK and C# language version supported by the project target frameworks. Projects target .NET 10 and currently use the SDK's default C# language version.
- Write readable, maintainable, idiomatic C# and preserve the established project conventions.
- Prefer LINQ method syntax over query syntax.
- Respect nullable reference types. Avoid unnecessary null-forgiving operators and fix nullability issues at their source.
- Dispose owned resources correctly and use asynchronous disposal when available.
- Propagate cancellation tokens through asynchronous operations when the API provides one.
- Use asynchronous APIs correctly and avoid blocking asynchronous work with `.Result`, `.Wait()`, or equivalent calls.
- Avoid unnecessary allocations and repeated enumeration where it harms clarity or performance.
- Follow secure coding practices, including parameterized database access and safe handling of untrusted input. Never add hard-coded secrets.
- Avoid unnecessary abstractions, dependencies, and unrelated refactors.
- Preserve existing behavior unless a change is explicitly requested.
- Add or update tests when observable behavior changes.
- Resolve relevant analyzer diagnostics introduced by a change. Do not suppress diagnostics merely to make the build pass.
- Use the narrowest justified suppression for a genuine exception and explain it at the suppression site.
- Avoid unrelated formatting changes and follow the repository's configured CSharpier and EditorConfig conventions.
- Run builds and relevant tests after modifications. Report commands that could not be executed and never claim validation succeeded unless those commands actually succeeded.

## Controller parameter binding

- Always annotate route parameters with `[FromRoute]` and query string parameters with `[FromQuery]` on controller actions, including optional parameters and parameters with validation attributes. Do not rely on implicit binding for either source.

## Extension methods

- Use C# extension blocks such as `extension(ApplicationUser user)` for all extension methods, including mappings, simulation code and test helpers. Group methods with the same receiver in one block. Avoid the legacy `this` parameter syntax.

## Domain enums

- Declare each domain enum in its own file under the domain project’s `Enums/` directory, using the domain’s `Enums` namespace. Keep enum declarations out of entity files.

## EF Core configuration

- Call `base.OnModelCreating(builder)` first, then use `builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly)` to discover entity configurations. Do not register them individually.
- Keep `IEntityTypeConfiguration<T>` implementations in the infrastructure assembly with parameterless constructors and avoid relying on discovery order.

## Mapping conventions

- Use `entity.ToResponse()` to create a response DTO from an entity.
- Use `request.ToEntity()` to create a new entity from a request.
- Use `entity.UpdateFrom(request)` to copy request values into an existing entity instance. Define it as an application-layer extension on the entity when it takes an application request type.

## Git changes

Do not create commits or push changes without explicit user approval.

## Notifications and templates

- Queue durable notifications through `INotificationService.QueueNotification` in the same scope and save as the business change. A queued notification does not confirm delivery. Keep short-lived secrets such as password reset tokens out of persistent notification data.
- Keep email and system conversation subjects and bodies in the embedded Scriban templates. Pass typed models, escape dynamic HTML values and keep private conversation text out of email alerts.
- Select delivery through the registered channel sender. Keep the processor and worker independent of feature-specific content.
- Register `MockNotificationService` in the simulation host that actually handles the commands. Simulations must never queue real deliveries.
- Update `.repodog-bootstrap.json` when adding, moving or renaming template resources, source files or tests. Check that project-name replacements still work in generated applications.

## Unit tests

- Name a unit-test project after the source assembly with a `.UnitTests` suffix. Mirror the source folder structure and name each test class after the class it tests. For example, tests for `src/Simulation/SimulationBuilder.cs` belong in `tests/Simulation.UnitTests/SimulationBuilderTests.cs`.
- Isolate the class under test with stubs, fakes or mocks for its collaborators. Reference the source project and keep the tests runnable without starting the application host or external services.
- Keep tests that exercise real components together in the integration-test project, including in-memory tests of framework wiring and composition.

## Integration tests

- Keep each test focused on one behaviour, using Arrange, Act and Assert sections. Extract repeated setup into focused helpers.
- Use the generated API client for supported operations. Regenerate it from the running API's OpenAPI document after contract changes.
- In notification integration tests disable the hosted notification worker, inject a fake email sender and explicitly run the scoped processor. Avoid polling, sleeps and timing-dependent delivery assertions.
