# Coverage progress

This log tracks local Apex coverage work on moxygen-sharp. Update it when a slice lands.

## Landed on master

PR #3 merged as `e3cf9f7` (`Merge pull request #3 from ZackFra/cursor/moxygen-coverage-3b68`). Base before that merge was `8084a40`.

| Commit | What it added |
| --- | --- |
| `6424f4a` | Triggers, custom objects, HTTP mocks, queueable, batch, savepoints |
| `4dceaac` | `@future`, scheduled jobs, email capture, standard fields, `Test.setCreatedDate` |
| `7fcf1c3` | SOSL `FIND`, custom-setting accessors, schema field tokens, `PageReference`, `JSON.serializePretty` |
| `c1cc203` | `@TestSetup`, custom metadata, custom labels, platform events, `JSONParser`, decimal helpers, managed-IV crypto, `Test.loadData` |
| `d577be9` | External-id upsert, picklist describes, `clone`, approval submit, `SelectOption`, standard controller |
| `6fefcae` | `undelete`, lead conversion, attachments, Visualforce `Page` references, `RestContext` |

Coverage suite on that merge: 24 Apex tests in `apex/coverage`.

## Landed after PR #3

PR #4 merged as `9ce3378` (`Merge pull request #4 from ZackFra/cursor/moxygen-aggregates-stubs-3b68`).

- Aggregate SOQL (`COUNT`/`SUM`/`AVG`/`MIN`/`MAX`) runs through Moxygen `aggregateQuery` and returns `AggregateResult` rows. `COUNT()` still uses `countQuery`.
- `SObject.RecordTypeId` and schema `RecordTypeId`.
- `ContentDocument`, `Messaging.EmailFileAttachment`, `Dom.Document`, and a local `Continuation`.
- `Test.createStub` with `StubProvider` for interfaces.
- Coverage suite after that merge: 25 Apex tests.

## Landed after PR #4

PR #5 merged as `d409cb5` (`Merge pull request #5 from ZackFra/cursor/moxygen-line-items-3b68`).

- `Product2`, `Pricebook2`, `PricebookEntry`, `OpportunityLineItem`, and `ContentDocumentLink`.
- `Opportunity.Pricebook2Id`.
- Coverage suite after that merge: 26 Apex tests.

## Still missing or partial

- Formula and roll-up fields
- Sharing, field-level security, and `WITH USER_MODE` enforcement (`WITH USER_MODE` is stripped so queries still run)
- Governor-limit enforcement; CPU and heap stay at 0
- Class stubs: `Test.createStub` returns a real instance for non-interface types because generated methods are not virtual
- Record types beyond the Master describe stub and stored `RecordTypeId`
- Real approval processes, flows beyond a no-op interview, and ConnectApi
- Lead conversion does not mark `IsConverted` because Moxygen rejects unknown Lead fields on update
- Named credentials, `InstallHandler`, and Visualforce beyond page references and DOM parsing

## Open on `cursor/moxygen-pricebook-seed-3b68`

- `Test.getStandardPricebookId` creates the standard price book on first use, so Moxygen tests that count every stored record stay unchanged.
- Master record type describe maps.
- `Order`, `OrderItem`, `CaseComment`, `Note`, and `FeedItem`.
- Coverage suite: 27 Apex tests.

## Next slice

Probe compile failures for remaining standard objects and platform APIs, then add the ones that unblock ordinary org Apex.
