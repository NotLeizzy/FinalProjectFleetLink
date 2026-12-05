# 02-configuration-and-adapters: Preserve configuration and UI helper behavior

Make database settings usable by a future WPF host through the existing environment override plus an appsettings-compatible file lookup, while retaining the current WinForms fallback. Split mixed helpers so rule/state logic is available from Core and color/UI adapters remain in the WinForms project with the same public namespace and behavior.

**Done when**: current WinForms startup/seeding and tests continue to resolve the database connection, future hosts can provide an appsettings.json connection string without WinForms references, and color-returning helpers remain app-side.
