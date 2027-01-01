# Coverage progress

This log tracks local Apex coverage work on moxygen-sharp. Update it when a slice lands.

Master is `189e4fa` (`Merge pull request #50`). Coverage on master after that merge is 275 Apex tests in `apex/coverage`. The next coverage branch is `cursor/moxygen-coverage-6-3b68`. Local coverage on the matcher slice branch is 280.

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
| #38 | `3f35295` | `JSONParser.readValueAs` and `readValueAsStrict`. |
| #39 | `45a31a2` | In-memory `COUNT`, `SUM`, `MIN`, and `MAX` roll-up summary fields. |
| #40 | `0388253` | Coverage progress log updated through the JSON strict, formula global, send-time email, and Holiday merges. Master coverage measured after this merge: 142. |
| #41 | `a43bb02` | `JSONParser` typed getters, `nextValue`, `skipChildren`, and `clearCurrentToken`. Coverage on that rebased branch: 149. |
| #42 | `12497d1` | Email `allOrNothing` throws `EmailException`. Contact and Lead recipient ids honor Email Opt Out. Coverage on that rebased branch: 159. |
| #43 | `b363ac4` | Coverage progress log updated through the JSON getter merge. Master coverage measured before that merge: 142. Coverage on the rebased getter branch: 149. |
| #44 | `eb58216` | CI runs on pull requests only, so a pull request shows one `test` check. |
| #45 | `f799bc7` | Task and Event formulas evaluate `What.Name`, `Who.Name`, and `Who.Email`. Formula apply runs after the query-row governor check. Coverage on that rebased branch: 163. |
| #46 | `c3e5951` | Recurring Holiday dates close the matching BusinessHours dates. Coverage on that rebased branch: 164. |
| #47 | `4b97060` | Formula `$Organization`, `$Profile`, `$UserRole`, `TODAY()`, and `NOW()`. `Messaging.renderEmailTemplate` renders template bodies. Coverage on that branch: 170. |
| #48 | `e726489` | JSONParser typed getters require the documented token, and `getCurrentToken` returns null when no token is current. Coverage on that branch: 180. |
| #49 | `746047c` | JSONParser structural `getText` and `getCurrentName`, formula `TIMENOW()` and `$Setup`, and documented mass-email limits. Coverage on that branch: 194. |

## Still missing or partial

- Formula gaps: managed-package namespaces. `$Organization`, `$Profile`, `$Setup`, `$UserRole`, `$Api`, `$System`, `$Permission`, `TODAY()`, `NOW()`, and `TIMENOW()` evaluate on `cursor/moxygen-coverage-5-3b68`. The default namespace form `$Label.c.CoverageGreeting` and `Label.c.CoverageGreeting` evaluate on that branch. This runtime has no managed namespace, so another namespace stays blank. The local current user role is `CEO`. `$Api` SOAP URLs use the local host `https://local.moxygen.sharp`. `$Permission` and `FeatureManagement.checkPermission` are true after `Test.assignCustomPermission`, or after the current user has a `PermissionSetAssignment` to a permission set that has a `SetupEntityAccess` row for that `CustomPermission`. `CustomPermission` rows are seeded lazily from `*.customPermission-meta.xml` on the first matching query. Permission set groups, session-based permission sets, profile-owned permission sets, and managed custom-permission namespaces stay unimplemented. `$Setup` merges hierarchy rows when `SetupOwnerId` or `Name` identifies the user, profile, or organization, and falls back to a single unlabeled row. Hierarchy `getInstance()`, `getInstance(owner)`, `getValues(owner)`, and `getOrgDefaults()` merge or return those same rows on `cursor/moxygen-coverage-5-3b68`. The schema catalog records `customSettingsType`. `$Setup` reads a referenced object only when that type is `Hierarchy`. Salesforce documents `$Setup` as a hierarchy custom setting merge field, and formula fields cannot use list custom settings, so `$Setup` ignores list settings and ordinary custom objects. List custom settings are keyed by `Name`: `getInstance(name)` and `getValues(name)` return that named row or `null` when missing, and `getAll()` returns a map of `Name` to row. Parent-relationship formulas, `$User` / `$Label`, polymorphic `What.Name` and `Who.Email`, and roll-up summaries also evaluate. Nested polymorphic paths such as `What.Account.Name`, and type-specific fields such as `What.BillingCity`, evaluate locally on `cursor/moxygen-coverage-5-3b68`. Salesforce formula fields generally cannot traverse polymorphic Task or Event `WhatId` and `WhoId`. The Salesforce-supported Task formula path is the hidden `AccountId` relationship, written as `Account.Name`. Task and Event calculate `AccountId` on `cursor/moxygen-coverage-5-3b68`, so `Account.Name` and `Account.BillingCity` evaluate. Shared Activities is not enabled. A custom lookup to Account does not supply `AccountId`; only a master-detail child of Account does. Client writes to `AccountId` are ignored. Changing a related Contact or Opportunity Account does not rewrite stored activity `AccountId` until the activity is saved or queried again. Roll-ups apply every `summaryFilterItems` entry with AND, including `equals`, `notEqual`, `lessThan`, `greaterThan`, `lessOrEqual`, `greaterOrEqual`, `contains`, `notContain`, and `startsWith`, on `cursor/moxygen-coverage-5-3b68`. Custom lookup and master-detail fields register child relationships on the parent, and custom parent relationship describe names use the field name with `__r`, on `cursor/moxygen-coverage-5-3b68`. Roll-up changes do not rewrite stored parent rows or fire workflow.
- JSON parser gaps: `VALUE_EMBEDDED_OBJECT` is unused. Token-type getter checks, a null `getCurrentToken`, structural `getText`, `VALUE_NULL` text `null`, and `getCurrentName` for object fields are on master. Invalid `JSON.deserialize` and `JSON.deserializeUntyped` input throws `JSONException` on `cursor/moxygen-coverage-5-3b68`, and `createParser` delays tokenization until `nextToken`. Number `getText` keeps the original token text on `cursor/moxygen-coverage-5-3b68`, so `1e2` stays `1e2` and is a `VALUE_NUMBER_FLOAT`. Trailing text after one JSON value stays invalid.
- Email lacks Visualforce templates. Mass email enforces 250 target ids and 5000 external recipients per GMT day on master, using the licensed-org default because the runtime has no edition. User ids do not count toward that daily mass limit. `reserveMassEmailCapacity` checks the daily limit and throws `HandledException`. Single-email limits are on `cursor/moxygen-coverage-5-3b68`: 150 recipients per message, 100 To / 25 Cc / 25 Bcc, a licensed-org daily 5000 external-recipient cap, `reserveSingleEmailCapacity`, and 10 `sendEmail` invocations per transaction. User target ids are exempt from the daily single-email cap. Each of `toAddresses`, `ccAddresses`, and `bccAddresses` is limited to 4,000 UTF-8 bytes, counting `;` separators. Mass email `targetObjectIds` must be contacts, leads, or users of one type, and specified `whatIds` must pair one-to-one with those targets and be Contract, Case, Opportunity, or Product, on `cursor/moxygen-coverage-5-3b68`. `allOrNothing` false returns those `INVALID_ID_FIELD` failures. Developer Edition daily limits and plain-address opt-out checks are not enforced. `renderEmailTemplate` body rendering, Contact and Lead recipient opt-out, and `allOrNothing` throwing `EmailException` are on master. `SEND` ignores opt-out.
- Holiday recurrence is on master. Holiday recurrence validation and computed `NextOccurrenceDate` are on `cursor/moxygen-coverage-5-3b68`. `IsRecurrence` is rejected on update. Holiday-to-BusinessHours affiliation is loaded from `BusinessHoursSettings` metadata on `cursor/moxygen-coverage-5-3b68`. The public Holiday sObject still has no BusinessHours lookup. A holiday named in that metadata applies only to the BusinessHours records whose `Name` the metadata lists. A holiday with no association metadata still applies to every non-24-hour business hours record. 24-hour business hours stay open on holidays, including associated holidays.
- Sharing, field-level security, and `WITH USER_MODE` enforcement. `WITH USER_MODE` is stripped so queries still run.
- Class stubs: `Test.createStub` returns a real instance for non-interface types because generated methods are not virtual.
- Record types load from `*.recordType-meta.xml` on `cursor/moxygen-coverage-5-3b68`. Describe maps are keyed by developer name, label, and id, and Master stays present. RecordType rows, including `IsActive`, seed lazily on the first RecordType query and on a `012` id lookup. Profile record-type assignment is on `cursor/moxygen-coverage-5-3b68`. The transpiler reads `*.profile-meta.xml` for the local current profile, matching `Admin`, `System_Administrator`, or `System Administrator`, and loads Salesforce `recordTypeVisibilities` fields `recordType`, `visible`, `default`, and `personAccountDefault`. `recordType` uses `Object.DeveloperName`, such as `Account.Business`. `isAvailable()` is true only when the record type is active and the current profile marks it visible. Master stays available when it is the only type on the object. `isDefaultRecordTypeMapping()` is true for the profile default of that object. Insert defaulting uses that available default when `RecordTypeId` is blank and the object has custom record types. An inactive record type stays unavailable even if the profile marks it visible. If no current-profile metadata is found, or the loaded profile lists no visibilities for an object, the previous fallback stays in place: active types are available and Master is the default mapping. `personAccountDefault` is parsed and ignored because Person Accounts are not modeled. Full field-level security and object permissions stay unimplemented. Coverage profile metadata marks Account Business visible and default, and Account Legacy not visible. Record-type picklist values load from `*.recordType-meta.xml` `picklistValues` on `cursor/moxygen-coverage-5-3b68`. Business processes and compact layout assignment are not loaded. Default `RecordTypeId` assignment on insert is on `cursor/moxygen-coverage-5-3b68`: a blank `RecordTypeId` receives the available default mapping before before-insert triggers, an explicit `RecordTypeId` is kept, and update does not rewrite that field. Salesforce documents that `RecordTypeId` appears only after at least one record type is created for the object, and `newSObject` uses null when no record type exists, so objects with only Master leave `RecordTypeId` null. Inactive record types are not chosen. Formula fields can read `RecordType.Name` and `RecordType.DeveloperName`, and SOQL can select those parent fields. Salesforce gives each object its own Master id; this runtime keeps Account Master at `012000000000000AAA` and generates stable `012` ids for other Master and custom types.
- Real approval processes, flows beyond a no-op interview, and ConnectApi beyond `ConnectApi.RecordUi.getPicklistValuesByRecordType`.
- Apex `Schema.DescribeFieldResult.getPicklistValues()` returns the field value union and is not filtered by record type, matching Salesforce. Record-type picklist availability uses `ConnectApi.RecordUi.getPicklistValuesByRecordType(objectApiName, recordTypeId)`. `Schema.RecordTypeInfo` has no picklist method. Dependent-picklist `validFor` / `controllerValues` stay empty. A custom record type with no `picklistValues` block for a field keeps every active field value. DML does not reject a picklist value that the record type omits.
- Visualforce beyond page references and DOM parsing.
- The repo has no `.page` files, so `ApexPage` stays empty until a page is registered or inserted.

## In progress

- `cursor/moxygen-coverage-6-3b68`: the local Apex test runner caches a compiled test assembly when Apex sources and runtime assemblies are unchanged. A repeated `moxygen-sharp test` run skips transpile and rebuild, and still runs from the caller working directory so metadata discovery keeps working. Local coverage: 275. Moxygen: 720. Later coverage slices stay on this branch.
- `cursor/moxygen-matcher-3b68`: `Pattern.matches` and `Matcher.matches` require the entire region. `Matcher.find` advances to the next match. Capturing groups, `lookingAt`, `start`, `end`, `replaceFirst`, `replaceAll`, `quoteReplacement`, `Pattern.quote`, `Pattern.split`, and `region` follow the Apex Matcher contract used by these tests. An unmatched optional group returns null. Coverage NUnit and CLI: 280. Moxygen: 720. Dependent picklist describe is in progress on `cursor/moxygen-dependent-picklists-3b68`.

## Next slice

Sharing, field-level security, and `WITH USER_MODE` remain unenforced. Managed-package label namespaces remain missing. Holiday association stays metadata-only because Salesforce does not document an Apex-queryable Holiday-to-BusinessHours junction. Dependent picklist `validFor` maps, business processes, and compact layout assignment remain unloaded. DML still accepts a picklist value that a record type does not assign.
