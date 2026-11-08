# Mapping SDK, Volunteer Task Board, and Community Voting Spike

## Scope and architecture

CommUnity is a .NET 9 MAUI app backed by a **local SQLite database**. This implementation covers three feature prototypes; it does not yet provide multi-device synchronization.

### Mapping SDK integration spike
- `MapPage` loads a local HTML asset (`Resources/Raw/community-map.html`) in a MAUI WebView.
- The HTML uses **Leaflet 1.9.4** via unpkg and **OpenStreetMap** tiles; an internet connection is required for library and tile downloads.
- Pins: infrastructure reports (red) and opt-in, geotagged care requests (blue). Invalid/unset coordinates are not pinned.
- Each popup shows a category, description, and status. Report pins link to native `ReportDetailsPage` via a controlled `community://report/<id>` URL intercepted in `MapPage.xaml.cs`.
- The "Locate me" action requests GPS only when tapped. Report/care forms can use GPS or manually supplied coordinates, with validation.
- No maps API key is needed for this **development spike**. Before production, assess tile usage limits/provider policy, reliability/offline support, map accessibility, caching, and privacy risk. Always retain OpenStreetMap attribution.

### Volunteer service task board
- Home -> Volunteer Tasks -> Post Task, search/filter or open task details.
- Signed-in users can post a pending task with required title, description, location and future schedule.
- Filtering: all tasks, available, my tasks, completed. Task details show schedule, status, location and description.
- An available task can be claimed exactly once, using an atomic conditional SQL update. Only the assigned volunteer can mark an in-progress task completed.
- Task states: `Pending -> In Progress -> Completed`. All changes persist to the existing SQLite file.

### Community voting and status tracking
- Home or Map -> Community Reports -> report details, votes, status and history.
- Signed-in users can add or remove their vote, one vote per report per normalized email address. `ReportVote` uses a composite unique index; vote count and vote ledger changes occur in a single SQLite transaction.
- Existing `Report.Votes` data is preserved as a legacy aggregate. Only new votes have ledger rows.
- Status states: `Active`, `In Progress`, `Resolved`. Reports can be filtered by status.
- Only an account with `User.Role == "Admin"` can update report status. Validation occurs in the database operation, not just in the page. Each real status change appends `ReportStatusChange` with timestamp and previous/new values. New signups default to Standard, so to test admin updates you need an existing seeded Admin account.

## Implementation notes
- New schema is initialized through SQLite `CreateTableAsync` on application startup/access. Existing rows are preserved and missing nullable columns are added.
- The database initialization is serialized to avoid simultaneous first-open races.
- The current auth system stores password data in a local prototype and holds the session in memory; **not production-grade authentication**. Replace with secure authentication and server-authorized permissions before deployment.
- The project is **local-first only**: claims and votes do not coordinate between separate device databases. A backend with authenticated users, authoritative writes, and synchronization will be required for a true community deployment.
- Precise care-request coordinates can expose sensitive locations; publishing them must remain opt-in and should use approximate locations or privacy controls in production.
- Map popups render user-provided strings as text, not HTML.
- No live map tile load, device permission flow, or native UI navigation was verified by automated tests.

## Manual verification checklist
1. Launch on Windows, visit Map; verify tiles and attribution load while online.
2. Create an infrastructure report with valid coordinates; verify red pin and popup -> report details.
3. Create a care request with deliberately public coordinates; verify blue pin and filters.
4. Use Locate me with location permission granted/denied; verify graceful handling.
5. Open Community Reports; filter status, vote twice (should remain one), remove vote, reload and confirm totals.
6. Sign in with an Admin account; update a report to In Progress then Resolved and confirm recorded history.
7. Create a volunteer task, find it via search, claim it, revisit My Tasks and mark complete.
8. Attempt a second claim from a different signed-in account; confirm it is rejected.
9. Restart the app and confirm locally persisted statuses, task assignments and vote totals.

## Verification performed
- Windows MAUI target `net9.0-windows10.0.19041.0`: builds successfully.
- Separate temporary .NET + SQLite integration smoke tests: **18 passed** (vote, duplicate vote, removal, status authorization/history, claim and completion).
- Manual UI, Android/iOS and remote multi-device integration tests remain to be performed.
