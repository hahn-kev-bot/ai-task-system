# Harmony fit: what it gives us and where it stops

Research for ticket [05-harmony-fit](../../.scratch/ai-task-system/issues/05-harmony-fit.md). Read 2026-11-20.

## Sources

All claims come from source read at these commits. A citation `H:path#Lx` or `L:path#Lx` resolves to the matching base URL plus the path.

- **H** = `sillsdev/harmony` at `b0998b624c82310c193c9ea03aaed5a7f292c387` (2026-11-19). Base: `https://github.com/sillsdev/harmony/blob/b0998b624c82310c193c9ea03aaed5a7f292c387/`
- **L** = `sillsdev/languageforge-lexbox` at `a629fa96e6391bfb497b8d25b13edf9cbd885877` (2026-11-19). Base: `https://github.com/sillsdev/languageforge-lexbox/blob/a629fa96e6391bfb497b8d25b13edf9cbd885877/`
- NuGet: `https://api.nuget.org/v3-flatcontainer/sil.harmony/index.json` and the `0.2.1-rc.488` nuspec, fetched 2026-11-20.

Anything marked **(inferred)** is my reasoning from the code, not something a source states or a test shows. Nothing here was run; no code was built or executed.

## 1. Data model

- **Commit**: `Id`, `ClientId`, a `HybridDateTime` (wall-clock time plus counter), `Metadata`, and an ordered list of `ChangeEntities` (H:src/SIL.Harmony.Core/CommitBase.cs#L10-L81). The local `Commit` adds a `Hash`/`ParentHash` chain and a checkpoint flag, none of which is serialised (H:src/SIL.Harmony/Commit.cs).
- **Change**: an app-defined class that records intent. It implements `NewEntity` (create) and/or `ApplyChange` (edit); the base classes are `CreateChange<T>`, `EditChange<T>` and `Change<T>` for one that does both (H:src/SIL.Harmony/Changes/Change.cs#L12-L86). Built in: `DeleteChange<T>` and `SetOrderChange<T>` (fractional `double` ordering) (H:src/SIL.Harmony/Changes/DeleteChange.cs, H:src/SIL.Harmony/Changes/SetOrderChange.cs). Each change is stored as JSON with a `$type` discriminator, addressed to one `EntityId` (H:src/SIL.Harmony.Core/ChangeEntity.cs, H:src/SIL.Harmony/Db/EntityConfig/ChangeEntityConfig.cs). The README says changes are "serialized and stored forever" (H:README.md#L93-L94).
- **Entity**: an app class implementing `IObjectBase`: `Id`, `DeletedAt`, `GetReferences()`, `RemoveReference()`, `Copy()` (H:src/SIL.Harmony.Core/IObjectBase.cs). An entity id belongs to one type for life (H:src/SIL.Harmony/SnapshotWorker.cs#L154-L165).
- **Snapshot**: the full JSON state of one entity as of one commit (H:src/SIL.Harmony/Db/ObjectSnapshot.cs). Snapshots are a cache of replay: they can be rebuilt from the commits with `RegenerateSnapshots()` (H:AGENTS.md "Substrate-author standards", H:src/SIL.Harmony/DataModel.cs#L225-L238). Not every commit keeps its snapshots; a full set is guaranteed only at checkpoints, at most `MaxChangesBetweenSnapshotCheckpoints` (default 100) changes apart (H:src/SIL.Harmony/SnapshotCheckpointPolicy.cs#L5-L15, H:src/SIL.Harmony/Config/HarmonyConfig.cs#L37-L41).
- **Projected tables**: with `EnableProjectedTables` (default true) the latest state of each entity is also written to an ordinary EF table per type, and `QueryLatest<T>` / `GetLatestObjects` query those with LINQ (H:src/SIL.Harmony/Config/HarmonyConfig.cs#L18-L22, H:src/SIL.Harmony/DataModel.cs#L314-L334).
- **Model versions**: every change type must be listed in an append-only model version; `ReconcileModelVersions()` must be called when a database is opened (H:README.md#L183-L222).
- **Local state**: a non-synced key/value table per database (`GetLocalState`/`SetLocalState`) (H:src/SIL.Harmony/DataModel.cs#L259-L290).

`DataModel` is the single public entry point: `AddChange(s)`, queries, point-in-time reads and sync (H:src/SIL.Harmony/DataModel.cs).

## 2. Storage

- EF Core is required; the host supplies a `DbContext` that implements `ICrdtDbContext` and calls `modelBuilder.UseCrdt(config)` (H:README.md#L19-L28, H:src/SIL.Harmony/Db/ICrdtDbContext.cs, H:src/SIL.Harmony/Db/CrdtDbContextOptionsExtensions.cs). Tables: `Commits`, `ChangeEntities`, `Snapshots`, `LocalState`, plus one per projected type (H:src/SIL.Harmony/Db/EntityConfig/).
- **A full replica (`DataModel`) is SQLite-only in practice.** The package depends on `Microsoft.EntityFrameworkCore.Sqlite` (nuspec for 0.2.1-rc.488). The query for "newest snapshot per entity", used by every current-state read, is raw SQL commented "SQLite only, not valid on Postgres" (H:src/SIL.Harmony/Db/SnapshotView.cs#L121-L145). Projected-table writes throw on any provider but SQLite (H:src/SIL.Harmony/Db/FastProjection.cs#L80-L90). Model-version reconcile needs SQLite JSON functions (H:src/SIL.Harmony/Db/CrdtRepository.cs#L453-L461). The conclusion "SQLite-only" is **(inferred)** from those four facts; no document states a support matrix.
- **A passive commit store can be any EF database.** Lexbox's server keeps commits in Postgres using only `SIL.Harmony.Core` (`ServerCommit`, with changes as opaque JSON and a `ProjectId` column) and never builds snapshots (H:src/SIL.Harmony.Core/ServerCommit.cs, L:backend/LexData/Entities/CommitEntityConfiguration.cs, L:backend/LexBoxApi/Services/CrdtCommitService.cs, `UseNpgsql` in L:backend/LexData/DataKernel.cs#L29). Such a server cannot answer "what are the current tasks".
- Consequence for us **(inferred)**: the VPS must serve the phone UI from current state, so it has to be a full `DataModel` replica, which means SQLite on the VPS as well as on the laptop.

## 3. Sync between two replicas

**API surface.** One interface, `ISyncable` (H:src/SIL.Harmony/ISyncable.cs#L3-L12):

```csharp
Task<Commit[]> AddRangeFromSync(IEnumerable<Commit> commits);
Task<SyncState> GetSyncState();
Task<ChangesResult<Commit>> GetChanges(SyncState otherHeads);
Task<SyncResults> SyncWith(ISyncable remoteModel);
Task SyncMany(ISyncable[] remotes);
ValueTask<bool> ShouldSync();
```

`DataModel` implements it. A sync is `await localDataModel.SyncWith(remote)` where `remote` is the host's `ISyncable` for the other replica (H:README.md#L172-L181).

**Algorithm** (H:src/SIL.Harmony/SyncService.cs#L19-L38): get local `SyncState`; ask the remote for the commits local lacks (the reply also carries the remote's state); compute what the remote lacks; add each side's missing commits to the other. Both directions are attempted even if one fails. `SyncState` is, per `ClientId`, the max timestamp, commit count and an XOR hash of commit ids (H:src/SIL.Harmony.Core/SyncState.cs). The send plan per client is in H:src/SIL.Harmony.Core/QueryHelpers.cs#L82-L99. Adding commits is idempotent: existing ids are filtered out (H:src/SIL.Harmony/DataModel.cs#L143-L165). Sync moves whole commits; there is no partial or filtered sync.

**Who initiates.** Whoever calls `SyncWith`. Harmony has no listener, scheduler, retry or push. In FW Lite the client always initiates, over HTTP, and the server only answers (L:backend/FwLite/FwLiteShared/Sync/SyncService.cs#L46-L99). Lexbox adds a SignalR notification after a successful push so other clients know to sync (L:backend/LexBoxApi/Controllers/CrdtController.cs#L43-L54) and a background service that triggers syncs (L:backend/FwLite/FwLiteShared/Sync/BackgroundSyncService.cs).

**Transport: the host builds all of it.** The README: "the implementation of the server side is left up to you ... You will need to scope the instance to the project as well as deal with authentication" (H:README.md#L173). The worked example:

- Client side: `CrdtProjectSync : ISyncable` wraps three HTTP calls through Refit: `GET /api/crdt/{id}/get` (sync state), `POST /api/crdt/{id}/changes` (get missing), `POST /api/crdt/{id}/add` (push), plus a health check behind `ShouldSync` (L:backend/FwLite/LcmCrdt/RemoteSync/CrdtHttpSyncService.cs#L89-L154).
- Server side: a controller with the same three routes, each behind a permission check (L:backend/LexBoxApi/Controllers/CrdtController.cs#L36-L72).

For our topology **(inferred)**: the laptop process calls `SyncWith` against an HTTP `ISyncable`; the VPS exposes three endpoints that forward to its own `DataModel` (cast to `ISyncable` for `AddRangeFromSync`, which is an explicit interface member, H:src/SIL.Harmony/DataModel.cs#L143). Both sides must serialise commits with `HarmonyConfig.JsonSerializerOptions` so change types resolve (H:AGENTS.md). Lexbox does not do exactly this (its server is a passive store), so the "DataModel on both ends over HTTP" shape has no worked example; Harmony's own tests sync two `DataModel`s in process (H:src/SIL.Harmony.Tests/SyncTests.cs).

**Also supplied:** `IJsonSyncableFactory.Create(dir)` gives an `ISyncable` that stores commits as one JSON Lines file per client in a folder (H:src/SIL.Harmony/JsonSyncableFactory.cs). Useful as an export or backup of full history **(inferred)**.

**ClientId.** A stable Guid per database per device, stored by the host; it must never be shared by two replicas or regenerated per run (H:README.md#L129-L137). Copying a database file to a second machine and writing from both strands commits permanently; open issue sillsdev/harmony#79 describes this and it is not fixed at this commit beyond the count+hash detection in `SyncState`.

## 4. Commit metadata and attribution

`CommitMetadata` has `AuthorName`, `AuthorId`, `ClientVersion` and `ExtraMetadata`, a free-form `Dictionary<string, string?>` with an indexer (H:src/SIL.Harmony.Core/CommitMetadata.cs#L3-L18). It is passed per call: `AddChange(clientId, change, commitMetadata)` (H:src/SIL.Harmony/DataModel.cs#L62-L68). It is a public property on the commit, so it is serialised and travels with sync (H:src/SIL.Harmony.Core/CommitBase.cs#L29), and it is stored as a JSON column on `Commits` (H:src/SIL.Harmony/Db/EntityConfig/CommitEntityConfig.cs#L40-L45).

So attribution to person / Claude in a chat / the sweep is supported, with these limits:

- **Granularity is the commit, not the change.** One commit may hold many changes; all share the metadata. One actor's action should be one commit.
- **Harmony never fills or checks it.** A null `commitMetadata` becomes an empty object (H:src/SIL.Harmony/DataModel.cs#L108). The commit hash covers only `Id` and parent hash, not metadata or changes (H:src/SIL.Harmony.Core/CommitBase.cs#L32-L40). Attribution is exactly as trustworthy as the host code that writes it.
- **`ClientId` identifies a replica, not an actor.** Person, chat and sweep can all write through the same replica, so the actor has to go in metadata.
- **Immutable after writing (inferred).** No API edits a stored commit; lexbox does rewrite a local-only `SyncDate` key on received commits (L:backend/FwLite/LcmCrdt/Utils/CommitHelpers.cs, L:backend/FwLite/LcmCrdt/RemoteSync/CrdtHttpSyncService.cs#L115-L119).

Worked example: FW Lite funnels every write through one `HarmonyChangeWriter` that builds metadata from the current user, refuses to write a commit with no author when `RequireCommitAuthor` is set, and lets a scope override the author (for "System" writes) through an `AsyncLocal` interceptor (L:backend/FwLite/LcmCrdt/Harmony/HarmonyChangeWriter.cs#L25-L40, L:backend/FwLite/LcmCrdt/CommitMetadataInterceptor.cs). It also filters and groups history by author with JSON queries on the metadata column (L:backend/FwLite/LcmCrdt/HistoryService.cs#L134-L146, #L191-L219).

## 5. History per entity

Harmony exposes point-in-time reads but no "list the changes to entity X" call:

- Supplied: `GetAtCommit<T>(commitId, entityId)`, `GetBeforeCommit<T>(commitId, entityId)`, `GetAtTime<T>`, `GetSnapshotsAtCommit`, and `OpenAtCommit` / `OpenBeforeCommit` for reading several entities at one point (H:src/SIL.Harmony/DataModel.cs#L347-L453, H:src/SIL.Harmony/ModelAtCommit.cs).
- Not supplied: a history list. The host queries the tables itself. `ICrdtDbContext` exposes `Commits` and `Snapshots`, and `ChangeEntities` has an `EntityId` column (H:src/SIL.Harmony/Db/ICrdtDbContext.cs, H:src/SIL.Harmony.Core/ChangeEntity.cs). FW Lite's `HistoryService.GetHistory(entityId)` is the worked example: commits left-joined to that entity's changes and snapshots, returning commit metadata with each line (L:backend/FwLite/LcmCrdt/HistoryService.cs#L292-L316). It uses linq2db (`SIL.Harmony.Linq2db`) for the join.

Caveats:

- `ChangeEntities` is keyed on `(CommitId, Index)` and has no index on `EntityId` (H:src/SIL.Harmony.Tests/DbContextTests.VerifyModel.verified.txt, `ChangeEntity<IChange>` block). The host can add one in its own model **(inferred)**.
- An entity changed by a cascade (section 7) has no `ChangeEntity` row naming it, and its snapshot for that commit may later be pruned, so table-based history can miss cascade touches. Open issue sillsdev/harmony#120 proposes an `EntityTouches` ledger to close this; it is not built.

## 6. Undoing one specific change

Harmony has no undo, revert or commit-removal API (a search of `src/SIL.Harmony` and `src/SIL.Harmony.Core` for "undo" and "revert" finds nothing; the only `UndoManager` is inside the vendored Yjs port for text documents, H:src/Ycs/Utils/UndoManager.cs). History is append-only and replayed in order, so undo has to be a new compensating commit. What that takes **(inferred design, built from the supplied reads)**:

1. Load the target commit and its `ChangeEntities`.
2. For each changed entity, read the state before with `GetBeforeCommit` and after with `GetAtCommit`.
3. Author changes that put back what that commit altered, in a new commit whose metadata names the actor and the commit being undone (for example `ExtraMetadata["undoes"]`).

The host has to build:

- **Inverse changes.** Either a hand-written inverse per change type, or one generic "set these fields to these values" change per entity type. Harmony ships neither. (FW Lite has a generic `JsonPatchChange<T>` in L:backend/FwLite/LcmCrdt/Changes/JsonPatchChange.cs that could serve as a pattern; I did not read it in detail.)
- **Un-delete.** A change that supports `NewEntity` revives a deleted entity, but it rebuilds the entity from the change's own data (H:src/SIL.Harmony/SnapshotWorker.cs#L122-L126; tests in H:src/SIL.Harmony.Tests/DeleteAndCreateTests.cs). An edit change that clears `DeletedAt` should also work, since edits are applied to deleted entities (H:src/SIL.Harmony/SnapshotWorker.cs#L128-L133), but no test shows it **(inferred)**.
- **Cascade restore.** Undoing a delete must also restore entities that were deleted or had references cleared by the cascade. Finding them means comparing `OpenBeforeCommit` with `OpenAtCommit`, since no ledger lists them (issue #120).
- **A policy for later edits.** If someone changed the same field after the commit being undone, a field-restoring undo overwrites that later edit. Harmony offers no help deciding; the host must detect it (compare the value at the commit with the latest value) and choose.

For the sweep's "mark done, revertibly" case the cost is small: one field (`done`/`completedAt`) on one task, so the inverse is a single edit change **(inferred)**.

## 7. Deletes and conflicts

**Deletes are soft.** `DeleteChange<T>` sets `DeletedAt` to the commit time (H:src/SIL.Harmony/Changes/DeleteChange.cs). The entity and all its history stay in the database; nothing is ever purged (snapshot cleanup is open issue #35). On delete, every entity whose `GetReferences()` includes the deleted id gets `RemoveReference` called, and the entity decides whether to clear the reference or delete itself, recursively (H:src/SIL.Harmony/SnapshotWorker.cs#L192-L219; sample: `Definition` deletes itself when its `Word` goes, `Word` clears `AntonymId`, H:src/SIL.Harmony.Sample/Models/Definition.cs, H:src/SIL.Harmony.Sample/Models/Word.cs). `GetLatest<T>` still returns a deleted entity with `DeletedAt` set (L:backend/FwLite/LcmCrdt/HistoryService.cs#L343-L344 relies on this); projected tables treat a deleted entity as a row delete (H:src/SIL.Harmony/Db/CrdtRepository.cs `NotifyProjectedChanges`, `ProjectedChangeKind.Delete`).

An edit that arrives after a delete is applied but the entity stays deleted (test `ApplyChange_ModifiesADeletedEntry`, H:src/SIL.Harmony.Tests/DataModelSimpleChanges.cs). A change that supports `NewEntity` revives it (test `NewEntity_UndeletesAnEntry`, same file). Changes are expected not to add references to deleted entities; `IChangeContext.IsObjectDeleted` exists for that check (H:src/SIL.Harmony.Core/IChangeContext.cs).

**Conflicts are resolved by total order, not by merging.** All commits are sorted by `(DateTime, Counter, Id)` and replayed in that order on every replica (H:src/SIL.Harmony.Core/CommitBase.cs#L25, H:src/SIL.Harmony.Core/QueryHelpers.cs `DefaultOrder`). A commit that arrives late is inserted at its place in history and snapshots after it are rebuilt from the previous checkpoint (H:src/SIL.Harmony/Db/CrdtRepository.cs#L482-L504). The result is last-writer-wins at the granularity of whatever a change sets: two edits to different fields both survive if they are separate change types or a patch, and two edits to the same field leave the later one (tests `ConcurrentEditsToSameEntity_LaterTimestampWins` and `..._ConvergeToSameValueOnBothReplicas`, H:src/SIL.Harmony.Tests/SyncTests.cs). The README puts the design burden on the app: "How detailed and specific you make your changes will directly impact how changes get merged" (H:README.md#L66). No conflict is surfaced to the app; the losing value remains only in history.

Ordering trusts wall clocks. The hybrid clock keeps one replica monotonic and advances past any timestamp it receives (H:src/SIL.Harmony.Core/HybridDateTime.cs), but a commit authored with a far-future clock wins until real time catches up (open issue #7). With two replicas the user controls, this is a small risk **(inferred)**.

Free text can be merged character-wise by storing a Yjs document in a field (H:README.md#L51); probably unnecessary for task titles **(inferred)**.

## 8. Keeping several users' data apart

Harmony has no notion of user, tenant or project inside a `DataModel`. One `DbContext` is one commit history, and sync exchanges all of it (sections 1 and 3). Options:

1. **One SQLite database per user per replica.** This is what FW Lite does per project: one `.sqlite` file each, with the `DbContext` connection chosen from the current project context (L:backend/FwLite/LcmCrdt/LcmCrdtKernel.cs#L164, L:backend/FwLite/LcmCrdt/CrdtProjectsService.cs#L106, #L255). The host must resolve the right database per request from the authenticated user, keep a `ClientId` per database, and scope sync endpoints by user. Isolation is by file; backup and deletion of one user are file operations **(last sentence inferred)**.
2. **One shared commit table with a scope column.** Lexbox's server does this with `ServerCommit.ProjectId` and a filtered query (H:src/SIL.Harmony.Core/ServerCommit.cs, L:backend/LexData/LexBoxDbContext.cs#L38). It works only for a passive store. A full `DataModel` has no such filter, so this does not fit a VPS that serves current state **(inferred)**.
3. **Per-area or per-project scoping inside one user's database** is ordinary entity modelling (an `AreaId` on entities) and gives no sync or access separation **(inferred)**.

Option 1 is the only one that works with a full replica on the VPS. Authentication and authorisation are entirely the host's (H:README.md#L173; lexbox's checks are in L:backend/LexBoxApi/Controllers/CrdtController.cs).

## 9. Packages, frameworks, maturity

- Packages: `SIL.Harmony` (the library), `SIL.Harmony.Core` (commit and sync primitives, enough for a passive server), `SIL.Harmony.Linq2db` (optional linq2db query support) (H:AGENTS.md layout table, H:src/*/\*.csproj).
- **Only prereleases are on nuget.org**: `0.2.1-rc.202` through `0.2.1-rc.488` for all three packages. No stable version is listed, although the repo has tags `v0.1.0` and `v0.2.0`. `0.2.1-rc.488` was built from the commit read here (nuspec `repository commit`).
- Target framework: `net10.0` only (H:src/Directory.Build.props, nuspec). EF Core 10.0.7 (H:Directory.Packages.props). MIT licence.
- API churn is real: lexbox pins `0.2.1-rc.481` (L:backend/Directory.Packages.props#L115-L117) and its `ISyncable.AddRangeFromSync` returns `Task` (L:backend/FwLite/LcmCrdt/RemoteSync/CrdtHttpSyncService.cs#L96), while rc.488 returns `Task<Commit[]>`. So the interface changed within seven release candidates **(the comparison is inferred from the two code bases)**.
- Maturity signals: in production under FieldWorks Lite; active (last push 2026-11-19); repo created 2024-05; 14 stars; 34 open issues and pull requests (GitHub API, 2026-11-20). The README still links to pre-rename paths (`src/Crdt/...`). Open correctness issues relevant to us: #79 (duplicated ClientId diverges silently), #89 (sync head truncates to milliseconds), #7 (future-dated commit). The user works on the library, which offsets much of the pre-1.0 risk **(inferred)**.

## 10. Gaps we would have to build

Sync and topology:

1. An HTTP `ISyncable` client on the laptop and three sync endpoints on the VPS that forward to the VPS `DataModel`. No worked example has a full `DataModel` behind the endpoints.
2. Sync triggering: when the laptop syncs (after each write, on a timer, on start), retry and offline handling, and optionally a push signal from the VPS.
3. `ClientId` creation and storage per database per device, and a guard against a copied database reusing one.
4. Authentication and per-user authorisation on every sync and data endpoint.
5. Calling `ReconcileModelVersions()` on open, EF migrations, and a release order so both replicas understand each other's change types (or `UnknownChangeHandling.Fallback`).

Storage and users:

6. Per-user database resolution (one SQLite file per user per replica), provisioning, and backup of the VPS files.

Domain:

7. Every entity (Area, Project, Task, Tag, Link) with `GetReferences` / `RemoveReference` / `Copy`, and every change type. Granularity of change types is our conflict policy, so it needs deliberate design (for example, what `RemoveReference` does to tasks when Claude deletes or merges a project).

Attribution:

8. A single write path that stamps every commit with actor kind (person, Claude chat, sweep), person id and session or sweep-run id, and refuses unattributed writes. One actor action per commit.
9. How the laptop and VPS processes learn which actor is calling them. Harmony cannot verify it.

History and undo:

10. A per-entity history query (join `Commits` and `ChangeEntities` by `EntityId`, add an index), and an activity feed by actor.
11. Undo: inverse or generic restore changes, un-delete, cascade restore, a rule for when later edits exist, and a link from the undo commit to the commit it undoes.
12. If history must show cascade effects exactly, something like the `EntityTouches` ledger of issue #120, or diffing before/after models.

Not offered at all:

13. Hard delete or history trimming. Everything written stays in every replica (matters if a user's data must be erasable: delete the whole database).
14. Partial sync, per-entity permissions, or change validation on receipt. A replica accepts any well-formed commit from an authorised peer.
