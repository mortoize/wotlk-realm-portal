# Native operation log

The native operations page queries Functions through a dedicated typed operations endpoint. It reads actual portal_receipts and portal_audit records via the EF Core DAL in the own MySQL database. Dummy orders are used only in explicit Dummy mode.

The backend revalidates the current GM and realm authority on each query. A scoped GM sees only its allowed realm rows and cannot select global administration history. Server-side filters cover kind, realm, status, text, UTC date range and page size; ordering uses timestamp plus stable record identity. Count and page are read in one repeatable-read snapshot. Text search is explicitly case insensitive. There is no bootstrap-last100 or silent audit-last2000 restriction in this query/storage path.

The page refreshes its current query every ten seconds and supports manual refresh. A FastForward status button uses the existing typed, authorized job-status operation, then reloads the query. Accepted/queued/reserved/unknown/partial/completed results remain distinct; realm acceptance is not a completion claim. Identifiers and the original optional reason are shown in expandable details. Actor IDs remain stable; current account names are resolved for visible rows only.

Character-action reasons are optional, including Race Change and FastForward. Empty and short reasons are accepted, with a 500-character limit. Exact target, current online/offline/dead requirements, GM authority, one-use previews and request deduplication remain enforced. The nearby character Realm selector uses the active realm and clears target/preview on change.

The state filter includes accepted, reserved, queued, applying, relocating, completed, cancelled, expired, failed, partial and unknown. Expired is a terminal result, never described as ongoing processing. All state/result labels are included in each locale. Later explicit actions cancel pending debounced search; delayed work cannot restore an older query. Failed requests clear the previous rows/count instead of presenting them under a new tab/filter. Controls remain available and retry uses the current query.


## Identity columns and filters (0.4.0-RC2)

The grid shows target character name + GUID, **current** target owner account name + ID, and executor name + immutable recorded actor ID. These are separate columns and filters; the target owner is never confused with the acting GM. The executor ID and character GUID come from the stored receipt. Current display names/target ownership are resolved read-only from the authorized realm/account databases for the visible page. Deleted/missing characters/accounts retain their recorded IDs with an explicit unknown fallback. Historical names/owners that were never saved are not fabricated; current ownership is labeled as such. Old audit rows with no immutable actor ID keep their original actor label.

`actor`, `character`, `targetAccount` parameters accept numeric IDs (exact, normalized) or case-insensitive partial names. Filters are combined before own-DB count/order/paging, along with realm/status/time/text. Realm+GUID keys prevent cross-realm collisions. Numeric character/actor IDs remain searchable even after deletion. Current-owner filtering needs a present character. Name lookups use bound literal patterns (wildcards are escaped), at most1000matches; exceeding the bound explicitly asks for a narrower query rather than silently truncating. No full account/character table is sent to Web.

Header inputs remain mounted through loading, empty and failed queries. Typing is debounced, late requests are cancelled, and edits reset the page. Switching to audit clears target-only filters; reset clears every identity field. Ascending/descending requests use canonical lowercase boolean values. Five locales preserve WoW names and IDs. No new database migration/native DML/schema changes are required.
