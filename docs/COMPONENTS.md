# Component and data ownership

Blazor Web App, global Interactive Server. Login is excluded from interactive routing and renders static SSR.

AppFrame owns the authenticated workspace shell. PortalSession owns account/realm/character selection, backend responses, quote invalidation and pending request identity. Typed IPortalBackend calls flow from Web to Functions; components never access native databases or SOAP.

- PublicLayout: landing, status, public armory projection.
- MainLayout → AppFrame → player pages. CharacterRow, CharacterSelector and QuotePanel are shared leaves.
- ServicesPage → FastForwardForm / ProfessionForm → typed quote → QuotePanel → Orders.
- Store → ProductTable; Trade → TradeTable and full manifest. Page owns filters, child receives IReadOnlyList and EventCallback.
- AdminLayout → separate AppFrame navigation. Admin settings are never returned in player snapshots.
- AdminCharacters → CharacterSearch (debounce/cancellation/exact selection) and the shared FastForwardForm.
- Focused admin editor components own local form copies; save produces a new immutable AdminSettings record.

Data flows down through parameters. Events flow up through EventCallback. PortalSession notifies shared workspace/header state. No native command text, connection string or payment secret is accepted by the dummy contract.
