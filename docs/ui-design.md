# WaterFlow UI Design: Public Site and Operations Console

Developer handoff for the approved WaterFlow UI mockup. Put this file at `docs/ui-design.md` in the WaterFlow repository. The clickable reference copy of the mockup is `ui-mockup.html`, beside this file in `docs/`. Open it in a browser to click through every screen.

- Product: WaterFlow, multi-tenant software for small water systems. First tenant: New Avenue Mutual Water Company (115 meter locations: 108 homes, 7 facilities).
- Stack: React frontend, ASP.NET Core Identity + JWT, EF Core / PostgreSQL, AWS IoT Core for LoRaWAN.
- Status: approved by Dale on December 28, 2026.
- Related specs: Feature 001 (Meter Reading Entry and Customer Import), Feature 002 (Audit and Logging), Feature 003 (Documents), Feature 004 (Site Layout and Operations Console).

## 1. How to use this document

- This document describes layout, navigation, and behavior. It does not replace Features 001, 002, or 003. Where a feature spec defines data, validation, storage, or API behavior, the feature spec wins.
- Routes, component names, and file names below are suggestions. If the repository already has conventions (route prefixes, folder layout, naming, UI library), follow the repository.
- All names, numbers, addresses, dates, balances, and contact details shown in the mockup are example data only. Do not seed them as real data. Contact details are placeholders such as `[Emergency phone number]` and `[board email]`.
- Two controls exist only to demonstrate the mockup and must not be built:
  - The "Public site / Operations console" switch above the mockup.
  - The "View as" role selector in the console header. In the real app the role comes from the signed-in user's token.
- The thin strips at the top of each mockup frame ("newavenue.example · Public site · no sign-in" and the "Example data" tags) are mockup labels, not product UI.
- The mockup's staff sign-in shows drawn fields, not inputs. The real sign-in is a normal Identity sign-in form.

## 2. Overview

WaterFlow has two areas that look and behave differently on purpose.

| | Public site | Operations console |
|---|---|---|
| Audience | Shareholders, residents, the public | Staff: Admin, Board, Meter Reader, Billing |
| Sign-in | None | Required (ASP.NET Core Identity + JWT) |
| Navigation | Top menu: Home, About Us, Services, Documents, Contact Us | Dark top bar plus left sidebar grouped into Overview, Operations, Administration |
| Look | Light, brochure-style website | Work tool: dark header, sidebar, dense tables |
| Tenant | Resolved by the server from the site hostname/subdomain | Taken from the signed-in user's tenant claim |

Moving between the areas:

- A small, low-contrast "Staff Login" link in the public site footer opens the staff sign-in page.
- After sign-in, staff land on the console Dashboard.
- "Sign out" in the console header ends the session and returns to the public Home page.

## 3. Suggested routes

These are suggestions only; defer to existing repository conventions.

| Area | Screen | Suggested route |
|---|---|---|
| Public | Home | `/` |
| Public | About Us | `/about` |
| Public | Services | `/services` |
| Public | Documents (all categories) | `/documents` |
| Public | Documents, one category | `/documents/:categorySlug` (slugs from `document_categories.slug`, Feature 003) |
| Public | Documents, search | `/documents?search=...&year=...` |
| Public | Contact Us | `/contact` |
| Staff | Staff sign-in | `/staff/login` |
| Console | Dashboard | `/ops` |
| Console | Meters & Readings: all readings | `/ops/meters` |
| Console | Meters & Readings: route walk | `/ops/meters/route` |
| Console | Meters & Readings: import | `/ops/meters/import` |
| Console | Customers & Accounts | `/ops/accounts`, detail `/ops/accounts/:accountId` |
| Console | Billing | `/ops/billing/:tab` (`cycles`, `rates`, `invoices`, `payments`, `delinquencies`) |
| Console | Gateways & Network | `/ops/network` |
| Console | Documents management | `/ops/documents` |
| Console | Audit Log | `/ops/audit` |
| Console | Settings & Users | `/ops/settings` |

Use real URLs (React Router or the repository's router) so links can be bookmarked and the browser Back button works. The mockup switches screens in memory only.

## 4. Public site

### 4.1 Shared layout

- Header: company mark and "New Avenue Mutual Water Company" on the left (clicking it goes Home); menu on the right with Home, About Us, Services, Documents, Contact Us. The current item is highlighted with an underline in the accent color and bold text.
- Content area below the header.
- Footer: "© New Avenue Mutual Water Company · Contact Us" on the left; discreet "Staff Login" link on the right, in muted text.
- No sign-in is required anywhere on the public site.

### 4.2 Home

Top to bottom:

1. Hero panel: small uppercase company name, headline ("Clean, reliable water for our shareholders"), one-line description, and two buttons: "Browse documents" (primary, opens Documents with all categories) and "Contact the board" (opens Contact Us). Headline and description are placeholders for the board's own text.
2. Three highlight panels in a row (stack on narrow screens):
   - Latest notice, with a "Notice" tag: the newest document in Notices (currently "President's Message: Rate Increase"). Link "Read the notice" opens it in the Documents preview.
   - Latest board minutes: the newest Board Meeting Minutes. Links "View" (opens preview) and "All minutes" (opens the minutes category).
   - Water quality, with a status tag: the newest Consumer Confidence Report. Links "View report" and "All reports". The status wording ("Meets standards" in the mockup) is example data; the board confirms the wording each year. Make it configurable or omit it until the board decides.
3. "Find a document": one pill button per category with its document count, each opening that category.

The President's Message, previously two scanned images on Home, now lives in Documents › Notices and is featured in the Latest notice panel (Feature 003).

### 4.3 About Us

- Heading and an introductory paragraph (placeholder for the board's text).
- Three panels:
  - The water system: "115 meter locations: 108 homes and 7 facilities..." with a "View company map" link that opens the map from Bylaws & Company Info.
  - Governing documents: short text with a "View ByLaws" link.
  - Resources: the site's one outside link, "Use water wisely", which opens in a new tab. It does not get a top-level menu slot (Feature 003).

### 4.4 Services

- Heading and an introductory paragraph (placeholder).
- Three panels:
  - Start or transfer service.
  - Billing and rates, with a "See notices" link to Documents › Notices.
  - Leaks and outages, with a "Contact Us" link.

### 4.5 Documents

Implements the display side of Feature 003.

Header row: "Documents" heading and subtitle on the left; on the right, a search box ("Search all documents") and a year filter ("All years" plus each year that has documents, newest first).

Body: two columns.

- Left: category list with live counts: "All categories" (total), then the seven categories in display order:
  1. Board Meeting Minutes (60 files, December 2013 through November 2024)
  2. Board Meeting Agendas (12 files: one from 2017, the rest from 2022 and 2023)
  3. Annual Shareholders' Meeting (10 items)
  4. Water Quality (9 items: CCRs for 2016–2020 and 2024, 2021 presentation, December 2021 bacteriological report, February 2022 activities presentation)
  5. Special Projects (Manganese Issue, Well 3 Rehabilitation Service)
  6. Bylaws & Company Info (ByLaws, company map)
  7. Notices (President's Message about raising rates)
  The selected category is marked with a left accent bar and a tinted background. Clicking a category clears the search and closes any preview.
- Right: the list heading (category name, or "Search results"), a hint ("Grouped by year, newest first" or "Newest first"), and the list.

Behavior:

- "All categories" with no search shows category cards: name, short blurb, and "N documents →". Clicking a card opens that category.
- Year-grouped categories (`group_by_year = true`: Minutes, Agendas, Annual Shareholders' Meeting, Water Quality) show one collapsible block per year, newest year first, newest document first within a year. The newest year is expanded by default; older years are collapsed.
- Flat categories (Special Projects, Bylaws & Company Info, Notices) show a single list, newest first.
- Search matches title, description, year, and category name, across all categories. Results are a flat list, each row tagged with its category, with a count line ("N matching documents across all categories").
- The year filter narrows the current category or the search results.
- No matches shows: "No documents match this search. Try a year, a category name, or a shorter word."
- Each document row shows title, document date, optional description, file type tag (PDF, Image, DOCX, PPTX), file size, a "View" button, and a "Download" link.
- "View" opens an inline preview above the list: title, category, date, type, size, "Download", and "Close preview". PDFs and images render inline; multi-page documents have Previous page / Next page controls. Multi-page scanned notices (the two-page President's Message) are shown page by page in sequence, or as one combined PDF (Feature 003 open question). Non-previewable types (DOCX, PPTX) fall back to "Open in new tab" or Download.
- Preview and download use the Feature 003 endpoint `GET /api/documents/{id}/download` with `mode=inline` or `mode=attachment`.
- The public Documents page has no upload, edit, or remove controls. Management happens in the console (see 5.8).

### 4.6 Contact Us

Three panels:

- Emergency, with a "24 hours" tag: the emergency phone number (placeholder `[Emergency phone number]`), "For leaks, breaks, or loss of water."
- Board of Directors: President, Secretary, Treasurer, each with the board email (placeholder `[board email]`).
- Mailing address (placeholder `[Company mailing address]`).

Board emails and the emergency phone number moved here from the old site (Feature 003).

### 4.7 Staff sign-in

- Reached from the footer "Staff Login" link.
- Centered card, max width about 380 px, with a dark header: "WaterFlow Operations" and "Staff sign-in".
- Short instruction, Email field, Password field, "Sign in" button, and "← Back to the public site".
- Real implementation: ASP.NET Core Identity sign-in issuing the JWT. Show a generic error on failure. Never log or display passwords or tokens.
- After sign-in, go to the console Dashboard (or to the page the user originally requested).

## 5. Operations console

### 5.1 Shell layout

- Top bar (dark): "WaterFlow" and "Operations · <company name>" on the left; on the right the signed-in user's name or role and a "Sign out" button. (The mockup's "View as" selector and "Example data" tag are not built.)
- Left sidebar (about 210 px), grouped:
  - Overview: Dashboard
  - Operations: Meters & Readings, Customers & Accounts, Billing, Gateways & Network
  - Administration: Documents, Audit Log, Settings & Users
  - Bottom: "Signed in as <role>".
  - The current item has a left accent bar and a highlighted background. Items the role can only view carry a small "view" label.
  - Sections the role cannot open are hidden. A group with no visible items is hidden.
- Content area to the right of the sidebar.
- Each screen starts with a header: title, a one-line subtitle (context such as the cycle or "example data" in the mockup), and actions on the right. When the role has view-only access, the header shows a "View only for <role>" tag and the write actions are hidden.

### 5.2 Dashboard

- Four tiles:
  - Readings received today (for example "108 / 115", with "96 LoRaWAN · 12 manual").
  - Meters not reporting (no uplink in 48 hours).
  - Leak / high-usage alerts (open and acknowledged counts).
  - Gateways online (for example "2 / 3").
- Two panels side by side:
  - Needs attention: list of items with status tags (possible leak, not reporting, gateway offline, re-read). "Open meters" link.
  - Billing snapshot: current cycle status, invoices paid last cycle, accounts past due over 30 days. "Open billing" link, hidden for roles without Billing access.
- Chart: readings received per day for the last 7 days.

### 5.3 Meters & Readings

Implements Feature 001. Header actions (hidden for view-only roles): "Import readings" and "Start route walk" (primary).

Tabs: All readings · Route walk · Import. (The mockup labels the middle tab "Route walk (mobile)"; use "Route walk", since the iPad is the primary field device.)

All readings:

- Filters: search (account, address, serial), source (All, Manual, LoRaWAN, Import, Estimated), status (All, Flagged, Unread).
- Table columns: Route, Account, Customer, Address, the previous two months' readings (for example Oct read, Nov read), this month's reading (Dec read), this month's usage, Source, Status.
- Usage is the difference between register values (Feature 001).
- Source shows how the reading arrived: manual, import, estimated, or lorawan. Manual and LoRaWAN readings share the same tables.
- Status values in the mockup: Read, Unread, Flagged, No access.

Route walk (field entry):

- Primary field device: the iPad, used with no internet connection on the route. Follow Feature 001 section 3 and 3.1. The mockup drew this as a phone-sized frame only to show the layout; on the iPad use the larger screen, for example the route list on the left and the current stop on the right in landscape.
- Top strip: "Route walk · <cycle>" and the offline/sync state, for example "Offline · 4 waiting to sync", plus a Sync button used on Wi-Fi.
- Progress: "87 of 115 read", "Stop N of 115", and a progress bar.
- Current stop: customer name, address, account number.
- Previous two months' readings and the normal usage, side by side.
- Large numeric entry for this month's reading.
- Live usage check as the value is typed: lower than last month ("lower than last month, check the dial"), far above normal ("far above normal, possible leak or misread", for example more than three times the average), otherwise "within normal range". Validation runs locally on the iPad.
- Status choices: Actual, No access, Meter broken, Estimated.
- Reader note (for example "lid buried, dial fogged") and optional "Photo of dial".
- "Save & next" saves locally and jumps to the next unread meter.
- Route list to pick a stop, showing each stop's status.
- Offline workflow (Feature 001): Download route before leaving Wi-Fi; each entry is saved to local storage (IndexedDB) with a client-generated UUID and the actual read time; Sync posts the queue to the batch sync endpoint, using the UUID as an idempotency key; rows clear only after the server confirms. Add to Home Screen so storage persists. An expired sign-in never clears unsent readings.

Import:

- Drop zone: CSV or Excel; PDF import is best effort and always goes through review.
- Customer import order (Feature 001): 1. Service locations, 2. Accounts, 3. Account–location links, 4. Meters.
- Preview table before saving: new rows (will be added), matched existing rows (skipped, never overwritten), conflicts (accept or reject one at a time).
- "Save import" and "Cancel". Imports are logged (who, when, what changed) and audited.

### 5.4 Customers & Accounts

- Header actions (write roles only): "Transfer service" and "New account" (primary).
- Filters: search (name, account number, address), status (All, Active, Closed).
- Table columns: Account, Name, Service location, Type (Home or Facility), Meter, Balance, Status (Active, Past due, Closed).
- Account numbers are the water company's own customer numbers, stored as text so leading zeros and letters are kept (Feature 001).
- Account detail / history panel: service start and transfer history, meter replacements (final and initial readings), and the note that usage history stays with the service location. Each account or location has an audit history showing who changed it, what changed, and when (Feature 002).
- Transfer service follows Feature 001 section 6.2 (transfer, start, stop).

### 5.5 Billing

- Header action (write roles only): "Run <cycle> billing".
- Tabs: Billing cycles · Rates · Invoices · Payments · Delinquencies.
  - Billing cycles: Cycle, Read window, Readings ready, Status (Open, Billed), Invoices.
  - Rates: Rate item, Amount, Effective. The mockup shows zero amounts on purpose; the board's real rate schedule goes here.
  - Invoices: Invoice, Account, Customer, Usage, Amount, Status (Paid, Sent, Past due).
  - Payments: Date, Account, Method, Amount, Recorded by.
  - Delinquencies: Account, Customer, Past due, Days late, Last notice.
- Billing is not yet covered by a feature spec; confirm the billing rules with Dale before building beyond the layout.

### 5.6 Gateways & Network

- Three tiles: Gateways online, Radios joined (of registered), Uplinks in the last 24 hours.
- Gateway table: Gateway, Site, Backhaul, Last seen, Meters heard, Status (Online, Offline).
- Panel "Meter radios not reporting": Location, DevEUI, Last uplink, Signal (SNR), Likely cause.
- LoRaWAN AppKeys are never shown, stored, or logged in WaterFlow; they live only in AWS IoT Core.

### 5.7 Documents management

Implements the admin side of Feature 003.

- Header action (Admin only): "Upload document" / "Close upload".
- Upload panel: Title (required), Category (required), Document date (required, defaults to today), Description (optional), and a drop zone for PDF, PNG, JPG, DOCX, or PPTX (up to 25 MB, Feature 003). Upload and Cancel buttons.
- Table: Title, Category, Date, Type, Uploaded by, Actions (Edit; Remove for Admin only).
- Remove opens a confirmation showing the document title, category, and date, with Remove and Cancel. Confirmed removal hides the document from the public site immediately, keeps the row as a soft delete, and writes an audit entry (Feature 002).
- Board users see the list view-only.

### 5.8 Audit Log

Implements the viewing side of Feature 002.

- Subtitle: "Who did what and when. Read only for everyone; rows cannot be edited or deleted."
- Filters: user, action, date range.
- Table: When, User, Action, Record type, Record, Correlation id. The correlation id links an audit row to the debug logs for the same request.
- Visible to Admin and Board only.

### 5.9 Settings & Users

- Admin only. Header action: "Invite user".
- Users table: User, Email, Role, Last sign-in, Status.
- Panels: Company (name, public site address, time zone) and Document categories (configurable per water company).

## 6. Roles and permissions

Roles: Admin, Board, Meter Reader (called Operator/Meter Reader in some notes), Billing.

| Section | Admin | Board | Meter Reader | Billing |
|---|---|---|---|---|
| Dashboard | Full | View | View | View |
| Meters & Readings | Full | View | Full | View |
| Customers & Accounts | Full | View | View | Full |
| Billing | Full | View | Hidden | Full |
| Gateways & Network | Full | View | View | Hidden |
| Documents (upload, edit, remove) | Full | View | Hidden | Hidden |
| Audit Log | Full | View | Hidden | Hidden |
| Settings & Users | Full | Hidden | Hidden | Hidden |

- Feature 003 limits document upload and removal to Admin. Feature 002 gives the audit list to admins and the board. The other rows are a proposal from the mockup; confirm with Dale before relying on them.
- Permissions must be enforced server-side on every API endpoint, using the role and tenant in the JWT. Hiding menu items or buttons in React is only a convenience; typing a URL or calling the API directly must still be rejected (403) for a role without access.
- Tenant isolation: every query is scoped by the tenant in the token (console) or by the hostname (public site). Never accept a tenant id from the client.
- Route guards in React redirect unauthenticated users to the staff sign-in and show a "not available to your role" message if a hidden section's URL is opened.

## 7. Responsive and offline behavior

- Field device: the iPad is the primary device for meter readers, used with no internet connection. Follow Feature 001: mobile-friendly web page that runs in Safari on the iPad, later installed as a PWA (service worker and manifest) before field use. Design the local save-and-sync from the start.
- Route walk on the iPad: large tap targets, numeric keypad for readings, previous two months visible, live usage check, visible pending-sync count, manual Sync on Wi-Fi.
- Public site on phones and tablets: the top menu collapses to a menu button; the Documents category list becomes a dropdown; document rows stack as single-column cards; highlight panels stack.
- Console on phones: the sidebar collapses to a menu; dashboard tiles stack one per row; tables scroll horizontally.
- Show times in the company's time zone (Pacific for New Avenue).

## 8. Visual design

- Public site: light background, accent color for links, active menu underline, and primary buttons; panels with a thin border and a tinted header strip.
- Console: dark top bar, light sidebar, accent color for the active sidebar item; status tags use green (good), amber (warning), and red (problem) text only.
- Use the repository's existing styles or component library if one exists. The mockup's colors are illustrative.
- Keep the two areas visually distinct: public site with top menu, console with dark header and sidebar.

## 9. Phased build order

1. Public site shell: header with five-item menu, footer with Staff Login, Home, About Us, Services, Contact Us.
2. Public Documents page per Feature 003: categories with counts, year groups, search, year filter, preview and download.
3. Staff sign-in, console shell (dark header, sidebar, sign out), route guards, and server-side role and tenant checks.
4. Console Documents management (Feature 003 upload, edit, remove with confirmation and audit).
5. Meters & Readings: readings list, route walk with offline save-and-sync for the iPad, import preview (Feature 001).
6. Dashboard tiles and panels, Gateways & Network.
7. Customers & Accounts, including transfer service and audit history.
8. Audit Log viewer (Feature 002).
9. Settings & Users.
10. Billing screens, after the billing rules are specified.

Phases can overlap with the feature build order already planned; the shells should exist before the feature screens so both areas share one look.

## 10. Acceptance criteria

Public site:

- The public menu shows only Home, About Us, Services, Documents, and Contact Us, and works without signing in.
- "Use water wisely" appears on About Us under Resources, not in the menu.
- Board emails and the emergency phone number appear on Contact Us.
- The President's Message appears in Documents › Notices and is featured on Home as the latest notice.
- Documents shows all seven categories with correct counts; minutes are grouped by year, newest first, with the newest year expanded.
- Search finds documents by title, description, year, and category across all categories; the year filter narrows results.
- View opens an inline preview with paging for multi-page files; Download downloads the file.
- The footer Staff Login link opens the staff sign-in; no public page exposes console data.

Operations console:

- Unauthenticated users who open a console URL are sent to the staff sign-in.
- The sidebar shows only the sections allowed for the signed-in role, per the matrix, and the API rejects disallowed requests even when called directly.
- View-only roles see no write actions and a "View only" indicator.
- Dashboard shows readings received today, meters not reporting, leak/high-usage alerts, and gateway status.
- The readings list shows the previous two months, this month's reading, usage, source, and status.
- On the iPad with no connection, a reader can download the route, enter readings with live usage checks, and sync later without duplicates or lost entries.
- Import shows a preview and never overwrites existing customers or readings.
- Admin can upload and remove documents; removal asks for confirmation and is audited; Board can view but not change documents.
- The audit log is read-only and filterable by user, action, and date range.
- Sign out returns to the public Home page.
- No screen displays or logs passwords, tokens, or LoRaWAN AppKeys.

## 11. Open questions

- Confirm the proposed role matrix rows beyond Feature 002 and Feature 003.
- Billing rules, rates, and delinquency workflow are not yet specified.
- Wording of the Home page water-quality status label.
- President's Message: combined PDF or multi-image viewing (Feature 003).
- Whether board-only private documents are needed later (Feature 003).
