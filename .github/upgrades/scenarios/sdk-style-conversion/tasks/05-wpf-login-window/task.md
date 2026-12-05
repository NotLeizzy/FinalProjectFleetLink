# 05-wpf-login-window: Add WPF login experience using shared authentication

Create `FleetLink.Wpf/LoginWindow` based on the WinForms `NewLoginForm` behavior and the supplied login reference image. Use a navy gradient/logo information panel and a styled sign-in panel with email, password show/hide, remember-email storage, forgot-password dialog, async sign-in state, inline errors, Enter submission, lockout countdown, accessibility names, and correct tab order. Call the existing `FleetLink.Core.Services.AuthService` and use the existing `Session`; do not duplicate authentication or session business rules. On success open a placeholder `MainWindow`.

## Research findings

- `Design/LOGIN_SPEC.md` is not present in the workspace; `Design/login-reference.png` exists and `Forms/NewLoginForm.cs` is the available design/behavior reference.
- `FleetLink.Core.Services.AuthService.LoginAsync(string?, string?)` already performs normalization, database lookup, password verification, deactivated-account handling, and `Session.Login`; WPF must call it directly and preserve its messages.
- `FleetLink.Core.Helpers.Session` exposes the shared `CurrentUser` and login state; LoginWindow must not create another session abstraction.
- The WinForms login uses the exact generic failure text `Invalid email or password`, deactivated text `This account is deactivated`, a five-failure/30-second UI lockout, `%AppData%\\FleetLink\\login.json` with only `rememberedEmail`, and the forgot-password support message.
- `FleetLink.Wpf/App.xaml` currently merges Colors, Icons, and Styles dictionaries and has no startup URI. It will start `LoginWindow` after this task; successful login opens the placeholder `MainWindow`.
- Existing WPF styles provide `SidebarBrush`, `CardBrush`, `BorderBrush`, `MutedBrush`, `ErrorBrush`, `PrimaryButtonStyle`, `IconButtonStyle`, `CardStyle`, `AppFont`, and `FluentIconsFont`; the new window will reuse these resources without adding packages.
- `FleetLink.Wpf` targets `net10.0-windows` and references only `FleetLink.Core`. The logo will be linked from the existing `Design/logo.png` as a WPF resource.

## Implementation constraints

- Do not modify WinForms forms, Core authentication, `testsettings.local.json`, or any credential values.
- Code-behind may manage WPF presentation state, persistence of the email-only preference, and call `AuthService.LoginAsync`; it must not duplicate authentication/session business rules.
- Password values must remain in memory only for the sign-in call and must never be serialized or logged.

**Done when**: WPF LoginWindow builds with 0 errors, uses the shared AuthService/Session, contains the requested visual and interaction elements, stores only the remembered email under `%AppData%\\FleetLink\\login.json`, opens the placeholder MainWindow after success, and validation is documented without printing credentials.
