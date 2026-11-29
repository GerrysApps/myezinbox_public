# Icon restoration checks

Run `dotnet run --project Tests/IconRestoration/IconRestoration.csproj` from the repository root. Pass an output directory after `--` to render UI samples at 100%, 125%, 150% and 200% scaling.

An optional second argument is the built application DLL path. This also checks all restored icons and `_ok.png` in the application's compiled WPF resources.

The harness compiles the actual toolbar, email header, account control, icon cache and PNG resources. In-memory substitutes isolate mail data, settings and navigation. It exercises hover mappings, all book states, state changes under the pointer, cached resource loading, repeated AI flashing, hover precedence, visibility, unload cleanup and compose/reply actions.

Live AI success/failure, browser integration and physical display scaling still require an application smoke test.
