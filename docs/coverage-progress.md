# Coverage progress

This log tracks local Apex coverage work on moxygen-sharp. Update it when a slice lands.

Master is `7a899fe` (`Merge pull request #37`). Coverage after that merge: 123 Apex tests in `apex/coverage`.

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

| PR | Merge | What it added |
| --- | --- | --- |
| #4 | `9ce3378` | Aggregate SOQL through `aggregateQuery`, `RecordTypeId`, `ContentDocument`, email file attachments, `Dom.Document`, local `Continuation`, interface `Test.createStub`. Coverage: 25. |
| #5 | `d409cb5` | `Product2`, `Pricebook2`, `PricebookEntry`, `OpportunityLineItem`, `ContentDocumentLink`, `Opportunity.Pricebook2Id`. Coverage: 26. |
| #7 | `1f3b2b4` | Lazy standard price book, master record type maps, `Order`, `OrderItem`, `CaseComment`, `Note`, `FeedItem`. |
| #10 | `65547c8` | Lead conversion marks status, `IsConverted`, converted ids, and `ConvertedDate`. |
| #11 | `d1128d8` | Missing String, Decimal, collection, Date, Datetime, Math, UserInfo, and EncodingUtil methods. `System.equals` compares strings case-sensitively. |
| #14 | `b697449` | Double literals such as `3.6` compile as C# `double`. Decimal literals stay `3.6m`. |
| #8 | `3a6f9ac` | Named credentials, `InstallHandler`, and DML options. |
| #15 | `4f4e600` | `System.isBatch`, `isFuture`, `isQueueable`, and `isScheduled` follow the running job. |
| #16 | `8989643` | Simple custom formula fields: same-record references, literals, `&`, numeric math, comparisons, `IF`, and blank handling. |
| #12 | `a7c5f91` | Campaign members, contact roles, and related CRM objects. Id prefix lookup is case-sensitive so `00K` and `00k` stay distinct. |
| #17 | `64af7c4` | `JSONGenerator` writing, pretty Salesforce spacing, and `writeObject`. |
| #18 | `7296e21` | `SingleEmailMessage` cc, bcc, reply-to, sender, org-wide address, what id, charset, in-reply-to, and activity/signature defaults. |
| #13 | `a42580c` | `LimitException` for SOQL queries, query rows, DML statements, DML rows, callouts, and SOSL. Future enqueues are counted. CPU and heap stay 0. |
| #19 | `2a78383` | Formula functions `TEXT`, `CASE`, `ISBLANK`, `ISNULL`, `BLANKVALUE`, `AND`, `OR`, and `NOT`. Coverage after this merge alone: 68. |
| #20 | `a8925da` | `Database.merge` reparents lookup children and returns those ids. Blank master fields still copy from the duplicate. Coverage: 71. |
| #21 | `6f6353d` | Coverage progress log updated through formula functions and merge reparenting. |
| #22 | `ce91a11` | `SingleEmailMessage` bcc sender, priority, references, template id and name, document and entity attachments, opt-out policy, and template flags. |
| #23 | `12e1434` | `JSON.serialize` and `JSON.serializePretty` walk custom Apex class fields, nested objects, lists, maps, and SObjects. Coverage: 78. |
| #24 | `8a94742` | Queryable `ApexClass`, `AsyncApexJob`, `CronTrigger`, `CronJobDetail`, `UserLicense`, and `BusinessHours`. Job rows follow the current test. `System.schedule` returns the `CronTrigger` id. |
| #25 | `f8a801e` | Coverage progress log updated through setup objects. |
| #26 | `e885aa4` | Formula fields evaluate with vendored sformula 5.0.1 hosted by Jint. The adapter rewrites function and field case. |
| #27 | `250389f` | `JSON.serialize` honors `suppressApexObjectNulls`, writes Salesforce dates, datetimes, and Blob Base64, and pretty-prints with Salesforce spacing. Nested deserialize round-trips. Coverage: 87. |
| #30 | `4894d50` | Coverage progress log updated through the formula engine and JSON serialize merges. |
| #32 | `0c2bb8f` | Parent-relationship formula fields such as `Account__r.Name` load the related record and evaluate through sformula. |
| #31 | `78d923f` | Queryable `ApexTrigger` and `ApexPage` setup objects, seeded lazily from registered triggers and pages. |
| #28 | `f9dd3a5` | BusinessHours weekday windows and `System.abortJob`. Default hours are 24x7 `America/Los_Angeles`, seeded lazily. |
| #29 | `24b7b7b` | Stored email template rendering and `MassEmailMessage` capture. Combined master coverage after these merges: 100. |
| #33 | `7f3164d` | Coverage progress log updated through BusinessHours, email templates, Apex setup, and parent-relationship formulas. |
| #34 | `13f8e37` | `JSON.deserializeStrict` rejects unknown Apex fields and SObject columns. `JSONGenerator.writeObject` reuses serialize. |
| #35 | `e6d3d48` | Formula fields evaluate `$User` and `$Label` through the sformula adapter. |
| #36 | `6182b8f` | Send-time email merge fields, opt-out checks, save-as-activity tasks, and custom headers. |
| #37 | `7a899fe` | Queryable Holiday records suspend weekday BusinessHours. 24-hour business hours stay open on holidays. Combined master coverage: 123. |

## Still missing or partial

- Formula gaps: roll-up summaries, polymorphic lookups, `TODAY` using the host clock, and other globals such as `$Organization` and namespaced labels. Parent-relationship formulas and `$User` / `$Label` now evaluate.
- `JSONParser.readValueAs` is in PR #38. Remaining parser gaps include `nextValue`, `skipChildren`, and the typed getters.
- Email still lacks Visualforce templates, `renderEmailTemplate`, mass-email limits, and opt-out checks for To/Cc/Bcc id recipients. `allOrNothing` still returns results instead of throwing `EmailException`.
- Holiday recurrence is stored and not expanded. Holiday-to-BusinessHours affiliation is not exposed, so every holiday applies to every non-24-hour business hours record.
- Sharing, field-level security, and `WITH USER_MODE` enforcement. `WITH USER_MODE` is stripped so queries still run.
- Class stubs: `Test.createStub` returns a real instance for non-interface types because generated methods are not virtual.
- Record types beyond the master describe stub and stored `RecordTypeId`.
- Real approval processes, flows beyond a no-op interview, and ConnectApi.
- Visualforce beyond page references and DOM parsing.
- The repo has no `.page` files, so `ApexPage` stays empty until a page is registered or inserted.

## In progress

- PR #38: `JSONParser.readValueAs` and `readValueAsStrict`. Rebased onto master. Local coverage: 139.
- PR #39: COUNT, SUM, MIN, and MAX roll-up summary fields. Rebased onto master. Local coverage: 126.

## Next slice

Land the JSON parser and roll-up pull requests after CI, then polymorphic formula lookups.
