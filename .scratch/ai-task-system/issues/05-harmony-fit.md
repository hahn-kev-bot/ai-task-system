# What Harmony gives us and where it stops

Type: research
Status: resolved
Blocked by: none

## Question

For Harmony (sillsdev/harmony, .NET CRDT): how do two .NET replicas sync (transport, who initiates, what the host app must supply), what storage does it need, how would data for several users be kept apart, and can its change history support attribution (who or what made a change) and undo of a specific change? Name the gaps we would have to build.

## Answer

Findings: [docs/research/harmony-fit.md](../../../docs/research/harmony-fit.md) (Harmony at `b0998b6`, lexbox at `a629fa9`).

- **Sync**: Harmony supplies the algorithm (`DataModel.SyncWith(ISyncable)`, whole commits, idempotent). The host supplies everything else: an HTTP `ISyncable` on the laptop, three endpoints on the VPS, auth, triggering and retry. The caller initiates; there is no push.
- **Storage**: EF Core. A full replica is SQLite-only in practice (inferred from SQLite-only SQL in core paths). The VPS serves current state, so it is SQLite too.
- **Users**: no tenant concept. One SQLite database per user per replica, resolved by the host.
- **Attribution**: supported. Each commit carries `AuthorId`, `AuthorName` and a free-form string dictionary, and these sync. It is per commit, unverified, and the host must stamp it on every write.
- **History**: point-in-time reads are supplied; a per-entity change list is a host query over `ChangeEntities`.
- **Undo**: none built in. It is a new compensating commit; the host builds inverse changes, un-delete, cascade restore and a rule for later edits.
- **Conflicts and deletes**: last-writer-wins by commit order at the granularity of our change types; deletes are soft, cascade through references, and nothing is ever purged.
- **Maturity**: net10.0 only, prerelease packages only (`0.2.1-rc.488`), API still moving.

Nothing was built or run; the "DataModel on both ends over HTTP" shape has no worked example.
