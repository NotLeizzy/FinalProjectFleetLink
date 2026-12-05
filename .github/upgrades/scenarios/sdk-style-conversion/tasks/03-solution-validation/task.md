# 03-solution-validation: Wire projects and validate behavior

Add FleetLink.Core to the solution, reference it from the WinForms app and any necessary test projects, remove obsolete package/source ownership from the app only where safe, build the complete solution with zero errors and no warnings, and run the existing configured login/integration test path without exposing credentials.

**Done when**: solution build is successful with 0 errors and 0 warnings, relevant tests pass, login validation succeeds or its environment limitation is documented, forms remain behaviorally unchanged, and progress evidence lists every changed file.
