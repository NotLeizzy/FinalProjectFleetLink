# W4 progress

- Fixed split StaticResource markup in `FleetLink.Wpf/LoginWindow.xaml`.
- Added the WPF login flow using the existing `AuthService` and shared `Session`; no Core authentication behavior was changed.
- Added async sign-in state, generic/deactivated errors, five-attempt 30-second lockout countdown, Enter submission, password visibility toggle, email-only remember storage, forgot-password dialog, tab order, and automation names.
- Added placeholder `MainWindow` and startup wiring.
- `FleetLink.Wpf` build: 0 errors.
- Full solution build: 0 errors; existing warnings remain in legacy projects.
- Account tests: 16 passed, 1 skipped (manual-only lockout test). Credentials were not printed or logged.
- `Design/LOGIN_SPEC.md` was absent; behavior was checked against `Forms/NewLoginForm.cs` and `Design/login-reference.png`.
