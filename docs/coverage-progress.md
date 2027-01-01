# Coverage progress

This log tracks local Apex coverage work on moxygen-sharp. Update it when a slice lands.

Master is `8a94742` (`Merge pull request #24`). Coverage after that merge: 82 Apex tests in `apex/coverage`.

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

## Still missing or partial

- Formula evaluation is still the hand-written engine. Remaining functions include `VALUE`, `LEN`, `LEFT`, `RIGHT`, `MID`, `DATE`, `TODAY`, `ROUND`, `ISPICKVAL`, `INCLUDES`, `NULLVALUE`, and the operators `&&`, `||`, and `!`. Cross-object formulas and roll-ups stay blank. The next formula change should host an existing engine rather than add more hand-written functions.
- `JSON.serialize` still lacks `suppressApexObjectNulls`, ISO-8601 Datetime output, Blob Base64, and Salesforce pretty-print spacing.
- Email still lacks `MassEmailMessage`, template rendering, custom headers, and send-time opt-out enforcement.
- Sharing, field-level security, and `WITH USER_MODE` enforcement. `WITH USER_MODE` is stripped so queries still run.
- Class stubs: `Test.createStub` returns a real instance for non-interface types because generated methods are not virtual.
- Record types beyond the master describe stub and stored `RecordTypeId`.
- Real approval processes, flows beyond a no-op interview, and ConnectApi.
- Visualforce beyond page references and DOM parsing.
- Setup gaps: `ApexTrigger`, `ApexPage`, `System.abortJob`, and `BusinessHours` weekday windows. `BusinessHours.isWithin` still returns true.

## In progress

- Host an existing Salesforce formula engine behind the current formula field reads. A bridge to a JavaScript or Java library is allowed.

## Next slice

Replace the hand-written formula evaluator with the existing engine that keeps the current formula tests passing.
