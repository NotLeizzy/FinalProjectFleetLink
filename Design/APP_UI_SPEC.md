# FleetLink – App-wide UI Spec (save as Design/APP_UI_SPEC.md)

Goal: every screen for every role (Administrator, Fleet Manager, Dispatcher, Maintenance Officer, Fuel/Finance Clerk) looks and feels like the new login screen: same colours, fonts, rounded shapes, spacing and states. UI ONLY.

## Hard rules (never break)
- Do NOT change anything in Data, Models, Services, database, permissions, role checks, business rules, validation, or event-handler logic.
- Do NOT rename controls, remove controls, or change which menu items/buttons are visible, enabled or hidden per role/branch.
- Do NOT change the text of validation or business-rule messages, or what a button does.
- Allowed: colours, fonts, sizes, padding/margins, anchors/docking, control styles, icons, layout order, owner-draw, new purely visual helper classes in UI/.
- Stay in Windows Forms. No MAUI, no WPF, no new NuGet packages, no paid libraries.
- After every step: run `git diff --stat`. If any file under Data, Models or Services changed, undo it and tell me.

## Look (reuse AppTheme from the login screen)
- Accent orange #F5A623 (hover/pressed darker), navy #0F2942, sidebar gradient navy #0B2A4A -> #14507A, page background #F8FAFC, card/surface white, border #E2E8F0, muted text #6B7C8F, error #D64545, success green, warning amber, info blue (define in AppTheme).
- Font: same family as the login (bundled font or Segoe UI). Sizes: page title 20 semibold, section title 14 semibold, body 10-11, table header 10 semibold uppercase muted, small 9.
- Rounded corners 12 px (cards, inputs, buttons), 8 px for small chips/badges. Anti-aliased, double buffered, no flicker.
- Spacing scale 4/8/12/16/24/32 px. Consistent page padding 24 px.

## Shell (main window)
- Left sidebar (about 240 px, collapsible to icons optional): navy gradient, logo tile on top, menu items with icon + text, selected item = orange left bar + lighter background, hover state; bottom: user card (name, role, branch) and "Sign out".
- Top header bar (white): page title on the left, branch name chip + user initials on the right.
- Content area: background #F8FAFC, 24 px padding, hosts the existing child forms/panels exactly the way the app does it today.
- Menu items shown per role must stay exactly the same as today.

## Shared components
- Primary button (orange), Secondary button (white with border), Danger button (red outline/solid), icon buttons for grid row actions.
- Inputs: rounded textbox with orange focus border, rounded combobox/date picker/numeric look consistent with it.
- DataGridView: no outer border, white rows with subtle zebra, 40 px row height, header muted uppercase on light background, orange-tinted selection, no row headers, flat, readable at 100/125/150% DPI.
- Status shown as a coloured text chip (same text as today, only colours differ). Do NOT change the underlying values.
- Cards: white, 12 px radius, 1 px border #E2E8F0, soft padding. Dashboard stat cards use real numbers already computed by the app.
- Dialogs: same fonts/colours, 12 px radius feel, primary action on the right, Cancel on its left.
- Page layout pattern for list screens: title + subtitle, toolbar row (search left, primary action right), grid card, optional footer/paging. For edit screens: card with a clean 2-column field layout, buttons at the bottom right.
- Tab order, AccessibleName, Enter/Esc behaviour stay as they are.

## Progress
Write one line per finished step to UI_PROGRESS.md as "APP step N done: ..." so a new chat or account can resume.
