# Coverage progress

This log tracks local Apex coverage work on moxygen-sharp. Update it when a slice lands.

Master is `19ab0b0` (squash of PR #53). Coverage on master after that merge is 637 Apex tests in `apex/coverage`. The next coverage branch is `cursor/moxygen-coverage-9-3b68`.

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
| #51 | `88d9f01` | Validation rules, approval processes, flows, XML, Visualforce controllers, describe metadata, class stubs, and broad DML, SOQL, language, and standard library fixes. Coverage: 440. |
| #52 | `6439f3b` | Corpus and org-check tooling, trigger and DML semantics, object and field-level security, name resolution, and `apex/probes2`. Coverage: 477. |
| #53 | `19ab0b0` | Generated standard schema, nullable primitives and enums, covariant collections, advanced SOQL, platform events, async Apex, and the corpus test runner. Coverage: 637. |

## Still missing or partial

- Formula gaps: managed-package namespaces. Picklist formulas `ISPICKVAL`, `TEXT`, and `CASE`, multi-select `INCLUDES`, `CASESAFEID`, and text `BEGINS` / `CONTAINS` evaluate on `cursor/moxygen-coverage-6-3b68`. A blank picklist makes `ISPICKVAL` false, a blank multi-select makes `INCLUDES` false, and a blank id makes `CASESAFEID` blank. `$Organization`, `$Profile`, `$Setup`, `$UserRole`, `$Api`, `$System`, `$Permission`, `TODAY()`, `NOW()`, and `TIMENOW()` evaluate on `cursor/moxygen-coverage-5-3b68`. The default namespace form `$Label.c.CoverageGreeting` and `Label.c.CoverageGreeting` evaluate on that branch. This runtime has no managed namespace, so another namespace stays blank. The local current user role is `CEO`. `$Api` SOAP URLs use the local host `https://local.moxygen.sharp`. `$Permission` and `FeatureManagement.checkPermission` are true after `Test.assignCustomPermission`, or after the current user has a `PermissionSetAssignment` to a permission set that has a `SetupEntityAccess` row for that `CustomPermission`. `CustomPermission` rows are seeded lazily from `*.customPermission-meta.xml` on the first matching query. Permission set groups, session-based permission sets, profile-owned permission sets, and managed custom-permission namespaces stay unimplemented. `$Setup` merges hierarchy rows when `SetupOwnerId` or `Name` identifies the user, profile, or organization, and falls back to a single unlabeled row. Hierarchy `getInstance()`, `getInstance(owner)`, `getValues(owner)`, and `getOrgDefaults()` merge or return those same rows on `cursor/moxygen-coverage-5-3b68`. The schema catalog records `customSettingsType`. `$Setup` reads a referenced object only when that type is `Hierarchy`. Salesforce documents `$Setup` as a hierarchy custom setting merge field, and formula fields cannot use list custom settings, so `$Setup` ignores list settings and ordinary custom objects. List custom settings are keyed by `Name`: `getInstance(name)` and `getValues(name)` return that named row or `null` when missing, and `getAll()` returns a map of `Name` to row. Parent-relationship formulas, `$User` / `$Label`, polymorphic `What.Name` and `Who.Email`, and roll-up summaries also evaluate. Nested polymorphic paths such as `What.Account.Name`, and type-specific fields such as `What.BillingCity`, evaluate locally on `cursor/moxygen-coverage-5-3b68`. Salesforce formula fields generally cannot traverse polymorphic Task or Event `WhatId` and `WhoId`. The Salesforce-supported Task formula path is the hidden `AccountId` relationship, written as `Account.Name`. Task and Event calculate `AccountId` on `cursor/moxygen-coverage-5-3b68`, so `Account.Name` and `Account.BillingCity` evaluate. Shared Activities is not enabled. A custom lookup to Account does not supply `AccountId`; only a master-detail child of Account does. Client writes to `AccountId` are ignored. Changing a related Contact or Opportunity Account does not rewrite stored activity `AccountId` until the activity is saved or queried again. Roll-ups apply every `summaryFilterItems` entry with AND, including `equals`, `notEqual`, `lessThan`, `greaterThan`, `lessOrEqual`, `greaterOrEqual`, `contains`, `notContain`, and `startsWith`, on `cursor/moxygen-coverage-5-3b68`. Custom lookup and master-detail fields register child relationships on the parent, and custom parent relationship describe names use the field name with `__r`, on `cursor/moxygen-coverage-5-3b68`. Roll-up changes do not rewrite stored parent rows or fire workflow.
- JSON parser gaps: `VALUE_EMBEDDED_OBJECT` is unused. Token-type getter checks, a null `getCurrentToken`, structural `getText`, `VALUE_NULL` text `null`, and `getCurrentName` for object fields are on master. Invalid `JSON.deserialize` and `JSON.deserializeUntyped` input throws `JSONException` on `cursor/moxygen-coverage-5-3b68`, and `createParser` delays tokenization until `nextToken`. Number `getText` keeps the original token text on `cursor/moxygen-coverage-5-3b68`, so `1e2` stays `1e2` and is a `VALUE_NUMBER_FLOAT`. Trailing text after one JSON value stays invalid.
- Email lacks Visualforce templates. Mass email enforces 250 target ids and 5000 external recipients per GMT day on master, using the licensed-org default because the runtime has no edition. User ids do not count toward that daily mass limit. `reserveMassEmailCapacity` checks the daily limit and throws `HandledException`. Single-email limits are on `cursor/moxygen-coverage-5-3b68`: 150 recipients per message, 100 To / 25 Cc / 25 Bcc, a licensed-org daily 5000 external-recipient cap, `reserveSingleEmailCapacity`, and 10 `sendEmail` invocations per transaction. User target ids are exempt from the daily single-email cap. Each of `toAddresses`, `ccAddresses`, and `bccAddresses` is limited to 4,000 UTF-8 bytes, counting `;` separators. Mass email `targetObjectIds` must be contacts, leads, or users of one type, and specified `whatIds` must pair one-to-one with those targets and be Contract, Case, Opportunity, or Product, on `cursor/moxygen-coverage-5-3b68`. `allOrNothing` false returns those `INVALID_ID_FIELD` failures. Developer Edition daily limits and plain-address opt-out checks are not enforced. `renderEmailTemplate` body rendering, Contact and Lead recipient opt-out, and `allOrNothing` throwing `EmailException` are on master. `SEND` ignores opt-out.
- Holiday recurrence is on master. Holiday recurrence validation and computed `NextOccurrenceDate` are on `cursor/moxygen-coverage-5-3b68`. `IsRecurrence` is rejected on update. Holiday-to-BusinessHours affiliation is loaded from `BusinessHoursSettings` metadata on `cursor/moxygen-coverage-5-3b68`. The public Holiday sObject still has no BusinessHours lookup. A holiday named in that metadata applies only to the BusinessHours records whose `Name` the metadata lists. A holiday with no association metadata still applies to every non-24-hour business hours record. 24-hour business hours stay open on holidays, including associated holidays.
- Object and field-level security from permission sets and profiles is enforced for `WITH USER_MODE`, `WITH SECURITY_ENFORCED`, `as user` DML, and `AccessLevel.USER_MODE` on `cursor/moxygen-coverage-7-3b68`. `System.runAs` switches the user and `Security.stripInaccessible` works. Record sharing and permission set groups are not implemented.
- Triggers see merged records, inserts and updates run in chunks of 200, read-only trigger records reject writes, and `addError` supports partial success. Restrict lookups block deletes and other custom lookups are cleared.
- `Test.createStub` stubs top-level concrete Apex classes on `cursor/moxygen-coverage-6-3b68`. Public, global, and protected instance methods forward to `StubProvider.handleMethodCall`. A null reply for a non-nullable primitive becomes 0 or false.
- Custom field and object metadata feeds describe results on `cursor/moxygen-coverage-6-3b68`. DML on custom objects enforces declared required, length, unique, and restricted-picklist constraints and applies insert defaults and auto-numbers. Custom fields on standard objects and global value sets load the same way. Standard value sets and standard field overrides are ignored.
- Inline SOQL works in `Database.getQueryLocator`, as a single-record receiver, and in batched for loops on `cursor/moxygen-coverage-6-3b68`. Binds accept indexers and method calls. Assigning a query to one SObject throws `QueryException` unless exactly one row matches. Primitives are C# value types, so some nullable uses still fail.
- Record types load from `*.recordType-meta.xml` on `cursor/moxygen-coverage-5-3b68`. Describe maps are keyed by developer name, label, and id, and Master stays present. RecordType rows, including `IsActive`, seed lazily on the first RecordType query and on a `012` id lookup. Profile record-type assignment is on `cursor/moxygen-coverage-5-3b68`. The transpiler reads `*.profile-meta.xml` for the local current profile, matching `Admin`, `System_Administrator`, or `System Administrator`, and loads Salesforce `recordTypeVisibilities` fields `recordType`, `visible`, `default`, and `personAccountDefault`. `recordType` uses `Object.DeveloperName`, such as `Account.Business`. `isAvailable()` is true only when the record type is active and the current profile marks it visible. Master stays available when it is the only type on the object. `isDefaultRecordTypeMapping()` is true for the profile default of that object. Insert defaulting uses that available default when `RecordTypeId` is blank and the object has custom record types. An inactive record type stays unavailable even if the profile marks it visible. If no current-profile metadata is found, or the loaded profile lists no visibilities for an object, the previous fallback stays in place: active types are available and Master is the default mapping. `personAccountDefault` is parsed and ignored because Person Accounts are not modeled. Full field-level security and object permissions stay unimplemented. Coverage profile metadata marks Account Business visible and default, and Account Legacy not visible. Record-type picklist values load from `*.recordType-meta.xml` `picklistValues` on `cursor/moxygen-coverage-5-3b68`. Business processes and compact layout assignment are not loaded. Default `RecordTypeId` assignment on insert is on `cursor/moxygen-coverage-5-3b68`: a blank `RecordTypeId` receives the available default mapping before before-insert triggers, an explicit `RecordTypeId` is kept, and update does not rewrite that field. Salesforce documents that `RecordTypeId` appears only after at least one record type is created for the object, and `newSObject` uses null when no record type exists, so objects with only Master leave `RecordTypeId` null. Inactive record types are not chosen. Formula fields can read `RecordType.Name` and `RecordType.DeveloperName`, and SOQL can select those parent fields. Salesforce gives each object its own Master id; this runtime keeps Account Master at `012000000000000AAA` and generates stable `012` ids for other Master and custom types.
- ConnectApi beyond `ConnectApi.RecordUi.getPicklistValuesByRecordType`. `Approval.process` runs approval processes from `*.approvalProcess-meta.xml` on `cursor/moxygen-coverage-6-3b68`, with entry criteria, multiple steps, approve, reject, recall, field updates, and queryable `ProcessInstance` objects. Other workflow actions, delegation, and reassignment are not implemented. Record lock APIs `Approval.isLocked`, `Approval.lock`, and `Approval.unlock` are on `cursor/moxygen-coverage-6-3b68`, including `LockResult` and `UnlockResult`. Locks count as DML, fail for a missing record, honor `allOrNothing`, and roll back with a savepoint. The local System Administrator can still update or delete a locked record.
- Apex `Schema.DescribeFieldResult.getPicklistValues()` returns the field value union and is not filtered by record type, matching Salesforce. Record-type picklist availability uses `ConnectApi.RecordUi.getPicklistValuesByRecordType(objectApiName, recordTypeId)`. `Schema.RecordTypeInfo` has no picklist method. Dependent picklists load `controllingField` and `valueSettings` from `*.field-meta.xml` on `cursor/moxygen-coverage-6-3b68`. `isDependentPicklist()` is true when a controlling field is present, and `getController()` returns that field token or null. `getPicklistValues()` still returns every active dependent value. `JSON.serialize` of a `Schema.PicklistEntry` includes `value`, `label`, `active`, `defaultValue`, and `validFor`. Independent entries serialize `validFor` as null. Dependent `validFor` is a Base64 bitset whose bits are read left to right. Bit N maps to index N in the controlling field `getPicklistValues()` list. Checkbox controllers use bit 0 for unchecked and bit 1 for checked. ConnectApi `controllerValues` maps a picklist controller value to its index, and maps checkbox controllers as `"false": 0` and `"true": 1`. A custom record type with no `picklistValues` block for a field keeps every active field value. DML does not reject a picklist value that the record type omits, and Apex DML does not reject a dependent value that is invalid for the current controlling value.
- Validation rules load from `objects/<Object>/validationRules/*.validationRule-meta.xml` on `cursor/moxygen-coverage-6-3b68`. Active rules run on insert, update, and upsert after before-triggers and before after-triggers. `ISNEW`, `ISCHANGED`, `PRIORVALUE`, and `REGEX` are supported. Failures use `FIELD_CUSTOM_VALIDATION_EXCEPTION` with the rule message and `errorDisplayField`, and `DmlException` exposes the per-row getters. A rule that sformula cannot compile or evaluate is skipped. Blank numbers count as zero.
- `Dom.Document`, `Dom.XmlNode`, `XmlStreamReader`, and `XmlStreamWriter` run on `System.Xml` on `cursor/moxygen-coverage-6-3b68`. Loading drops whitespace-only text and processing instructions.
- Visualforce `PageReference`, `Cookie`, `ApexPages` messages, `StandardController`, `StandardSetController`, and `Test.setCurrentPage` are on `cursor/moxygen-coverage-6-3b68`. `getContentAsPDF` returns a placeholder PDF. Visualforce markup is not rendered.
- Autolaunched and record-triggered flows run from `*.flow-meta.xml` on `cursor/moxygen-coverage-6-3b68`. Screens, waits, scheduled paths, and non-Apex actions are unsupported, and triggered flows run one record at a time.
- DML and SOQL on `cursor/moxygen-coverage-6-3b68` support `ALL ROWS`, cascade delete and undelete, compound `Name`, audit fields, the `merge` statement, required fields on common standard objects, `COUNT_DISTINCT`, and binds in dynamic SOQL. `GROUP BY ROLLUP` and `CUBE` work on `cursor/moxygen-coverage-8-3b68`.
- Collections support `Comparable` and `Comparator` sorting, `deepClone`, value equality, and custom `equals`/`hashCode` keys. `TimeZone`, `Location`, `Address`, and more `Crypto` and `String` methods exist. Local `Datetime` accessors and one-argument `format` follow the user's time zone.
- The repo has no `.page` files, so `ApexPage` stays empty until a page is registered or inserted.

## Coverage-8

- `cursor/moxygen-coverage-8-3b68`: generated standard schema, missing platform APIs, advanced SOQL and SOSL, platform events, callouts, limits, decimals, and class structure fixes. Local coverage NUnit and CLI: 637.
- `scripts/gen-standard-schema.py` generates standard objects and fields from the MIT-licensed data in `third_party/salesforce-schema`. Generated fields are writable and nillable. History and change events are not produced automatically.
- `Finalizer`, `Request`, cache partitions, `OrgLimits`, field sets, `Invocable.Action`, cursors, and `Database.emptyRecycleBin` are available.
- SOQL supports `FIELDS(STANDARD)`, `ROLLUP`, `CUBE`, `GROUPING`, aliases, and multi-level traversal. `FIELDS(ALL)` and `FIELDS(CUSTOM)` are rejected, as in Apex. SOSL supports `RETURNING` clauses. Assigning a `__r` parent resolves external ids on DML.
- Platform events are delivered by `Test.getEventBus().deliver()` or `Test.stopTest`. `Math.round` uses half-even rounding. `FinalException` cannot be caught.

## Coverage-9

- `cursor/moxygen-coverage-9-3b68`: fixes driven by real-world Apex test suites. Local coverage NUnit: 847.
- `third_party/salesforce-schema/catalog.txt` describes 3,766 standard objects. The transpiler generates the ones a project uses and the runtime registers others lazily. `moxygen-schema.json`, written by `scripts/export-schema.py`, adds org-specific schema. See `docs/standard-schema.md`.
- Every `packageDirectories` entry in `sfdx-project.json` loads. Namespaced metadata and legacy `.object` files are supported.
- Reading an unqueried field throws `SObjectException`. `MOXYGEN_LENIENT_FIELDS=1` disables the check.
- The default user runs in GMT. `MOXYGEN_TIMEZONE` changes the zone for `Date.today()`, local `Datetime` methods, SOQL date literals, formula `TODAY()`, and `UserInfo.getTimeZone()`.
- Duplicate rules and matching rules load from metadata. They apply on DML, honor `DuplicateRuleHeader.allowSave`, record `DuplicateRecordSet` and `DuplicateRecordItem`, and back `Datacloud.FindDuplicates`.
- SOQL supports `DISTANCE` with `GEOLOCATION`, `toLabel`, `FORMAT`, and multi-hop filters. Flows support transform elements, platform event triggers, and `Process.Plugin`.
- Query projection, `ORDER BY`, and record round trips are faster.
- Record sharing applies under `System.runAs` in `with sharing` and `inherited sharing` classes and in `USER_MODE`. It covers org-wide defaults, ownership, the role hierarchy, groups and queues, manual shares, and View All and Modify All, for SOQL, SOSL, DML, and `UserRecordAccess`.
- `format()` on numbers follows the user's locale, groups digits, and rounds to three fraction digits. Arithmetic mixes `Decimal` values with `Math` results.
- `Date` and `Datetime` accept years outside 1 to 9999. `Set<SObject>` compares by value, `replaceAll` follows Java escaping, and `sendEmail` rejects a message without recipients.
- `NumericConversionRepair` uses compiler diagnostics to insert the conversions Apex allows between `Double` and `Decimal`, resolve ambiguous `Math` calls, and unwrap nullable booleans. `Math.mod` on `Long` values returns a `Long`.
- `isSet` is true for a queried field that holds null. `Map<Id, SObject>` accepts `AggregateResult` rows. Doubles print with a fraction digit, and a null string returned from a call concatenates as `null`.
- Profiles carry `UserType`, administrators have `ObjectPermissions` rows, and restrictive user permissions stay off. Queues load from metadata. `DomainCreator`, `Messaging.CustomNotification` setters, HTML entity decoding, and the flow email action are supported.
- `check-run` reports include assertion values, source lines, and failing generated code. `scripts/corpus-show.py` prints them.

## .NET 10

- `cursor/moxygen-dotnet10-3b68`: the build moves from .NET 8, whose support ended in November 2026, to .NET 10 LTS with Roslyn 5.12. Generated code compiles as C# 13 because C# 14 rebinds a member named `field` inside property accessors. ApexSharp stays at upstream `4eb5983`, its last commit.

## Coverage-10

- `cursor/moxygen-dotnet10-3b68`: a second round of `wide4` fixes. Local coverage NUnit: 893. Before the session change below, 4,853 of 5,214 `wide4` tests passed (up from 4,173), and 3,043 default tests pass. Before the standard defaults below, 2,038 of 3,118 `blind3` tests passed (up from 2,020).
- Activity lookups expose one child relationship, resolved to `Task`. Metadata files with percent-encoded names load, and `unpackagedMetadata` and `seedMetadata` directories are included.
- `standardValueSets` metadata and default standard picklists load. Standard fields report lengths and read-only and required flags.
- `DMLOptions.optAllOrNone` is null until set. Passed to `Database.insert` or `Database.update`, an unset value allows partial success, as checked in an org.
- Derived fields include `Order.StatusCode`, `Order.TotalAmount`, `Task.IsClosed`, `Contract.EndDate`, and `Quote.IsSyncing`. `addError` errors clear after a failed all-or-none DML call.
- `UserRecordAccess` honors the running user's permissions, and `PermissionSetAssignment` rows carry `IsActive` and `IsRevoked`.
- `WebServiceCallout.invoke` accepts typed response maps, `@WebService` is recognized, and the `aiplatform` Models API compiles and throws `ModelsAPIException` when called.
- Saved standard records get Salesforce's defaults, such as `Lead.Status` and `Task.Priority`. Opportunity stage drives `IsWon`, `IsClosed`, `Probability`, `ForecastCategory`, and `ExpectedRevenue`.
- `ConcatenationText` uses compiler types so concatenated values print as Apex does: `null`, `true`, `false`, and dates with a time.
- Invalid Contact and Lead emails, whitespace in parsed numbers, null ids in `Map` constructors, and `OFFSET` above 2000 are rejected.
- `scripts/org-eval.py` evaluates Apex snippets in an org and locally and compares the values.
- Case and Lead assignment rules run from `assignmentRules` metadata when `DMLOptions.assignmentRuleHeader` asks for them.
- Criteria-based and owner-based sharing rules load from `sharingRules` metadata and produce `Rule` share rows.
- Change Data Capture triggers receive events after `Test.enableChangeDataCapture()`.
- State and country picklists turn on with `Address` settings metadata or `MOXYGEN_STATE_COUNTRY_PICKLISTS=1`.
- `Auth.SessionManagement.getCurrentSession()` throws an uncatchable `UnexpectedException` in tests, as in an org. This fails 35 tests in one `wide4` project that expects to catch it.
- `wide5` adds 100 projects. Its baseline passed 3,461 of 6,562 tests.

## Coverage-11

- `cursor/moxygen-coverage-11-3b68`: fixes from the `wide5` corpus and from comparisons with an org. Local coverage NUnit: 923.
- `wide5` passed 6,170 of 6,562 tests on the integrated code, up from 3,461, with 6,539 runnable. The default corpus passed 3,044 of 3,072. `blind3`, which guides no fixes, passed 2,103 of 3,118, up from 2,038.
- Two batches of org comparisons rose from 49 to 64 of 73 and from 22 to 51 of 62.
- Saved text is trimmed, emails are lowercased, and picklist values take their declared casing. `ORDER BY` ignores case.
- Line items roll up into `Opportunity.Amount` and `TotalOpportunityQuantity`. Campaign members, contact roles, cases, events, email messages, assets, and `LastActivityDate` derive their fields.
- Lead conversion copies fields, moves activities and campaign memberships, adds a primary contact role, and rejects invalid statuses.
- Duplicate price book entries and campaign members, circular account hierarchies, out-of-range numbers, overlong standard names, and updates of deleted or unknown rows are rejected.
- `third_party/salesforce-schema/describe.tsv` holds labels, lengths, and scales for fields of 31 common standard objects.
- Workflow field updates, custom `__History` objects, `CustomNotificationType` metadata, `System.Label.get`, and `Messaging.sendEmailMessage` are supported.
- The transpiler handles more covariant collections, inherited `toString`/`equals` for interfaces, shadowed `AccessLevel`, and overridable `DmlException` methods. Regex follows Java flags and reports `StringException`.
- Remaining gaps: dangling and mistyped lookup ids are accepted, the `Industry` picklist is abbreviated, and queried currency values and aggregates omit trailing decimals.

## Coverage-12

- `cursor/moxygen-coverage-12-3b68`: fixes driven by side-by-side comparisons with a live org. Matches went from 79 to 107 of 112 describe and SOQL snippets, 62 to 109 of 129 DML and platform snippets, and 93 to 115 of 121 standard library snippets. Local coverage NUnit: 945. 3,045 of 3,072 default tests pass (up from 3,044), 6,212 of 6,562 `wide5` tests pass (up from 6,170), and 2,104 of 3,118 `blind3` tests pass (up from 2,103). The one `wide5` test that stopped passing calls `Test.startTest` twice, which Salesforce rejects.
- `scripts/org-eval.py` caches org results, can show only differences, and times out local runs.
- `third_party/salesforce-schema/org-describe.tsv` holds describe flags, precision, defaults, and picklists for 31 standard objects. Non-checkbox literal defaults are reported by `getDefaultValueFormula`.
- Whole-number `SUM` and `AVG` results print as `100.0`, and `getSObjects` returns null for empty subqueries.
- DML validates lookups on core objects and applies line item pricing, event time, and user alias rules. DML, upsert, undelete, and merge errors carry more detail. Limits, `Test.startTest`/`stopTest`, and async API errors follow the org.
- Collections print through `ApexText`, with sorted map and set keys and at most ten items. Decimal precision, date formatting, escaping, JSON input errors, and regex quoting were corrected. `String.split` follows Apex even when a project declares its own `split`.
- `wide6` adds 120 more projects. Before this slice, 3,822 of its 5,911 tests passed.
- Remaining gaps: `Database.merge` copies blank master fields, `Task.WhatId.getReferenceTo` is short, and `GROUP BY` accepts non-groupable fields.

## Coverage-13

- `cursor/moxygen-coverage-11-3b68`: fixes found in `wide6`. Local coverage NUnit: 976. 5,575 of 5,911 `wide6` tests pass (up from 3,822), with 1,963 of 1,971 files compiling. 3,054 of 3,072 default tests pass (up from 3,045), 6,214 of 6,562 `wide5` tests pass (up from 6,212), and 2,428 of 3,118 `blind3` tests pass (up from 2,104).
- `FlexQueue`, `Test.enqueueBatchJobs`, `EventBus.publishWithAccessLevel` callbacks, `DomainParser`, data categories, and `EntityParticle` are supported. `System.isQueueable()` is false in finalizers, and `QueryLocator` batches record a `BatchApexWorker` job.
- The transpiler accepts the `<>` operator, spaced comparison operators, `Datetime` arithmetic, methods in triggers, casts to `Batchable<Object>`, and more overload and casing cases.
- Legacy permission set, profile, and custom permission files load. Class access, role groups, extra standard profiles, and person account record types are available.
- `SObject.put` rejects values of the wrong type. `TOMORROW` and `NEXT_N_FISCAL_QUARTERS` have the right bounds, and built-in picklists fall back to catalog values.
- Remaining gaps: queueable and batch jobs share state with the caller, and lookup filters are not enforced.

## Coverage-14

- `cursor/moxygen-coverage-11-3b68`: async job copying and another pass over `wide5`. Local coverage NUnit: 992. 3,056 of 3,072 default tests, 6,262 of 6,562 `wide5` tests, and 5,592 of 5,911 `wide6` tests pass. `blind3` holds at 2,428 of 3,118.
- Queueable, batch, and scheduled jobs run on a deep copy of their state. Non-stateful batches restart each phase from the submitted state. `JSON.deserialize` skips field initializers.
- Content libraries expose root folders, memberships, and permissions. `ConnectApi.NavigationMenu` is supported, and string search, JSON depth, and time zone ids follow the org.
- Remaining gaps: jobs accept some state the org cannot serialize, and lookup filters are not enforced.

## Coverage-15

- `cursor/moxygen-coverage-11-3b68`: permissions, lookup filters, duplicate rules, and Salesforce Files. Local coverage NUnit: 1,017. 3,056 of 3,072 default tests, 6,282 of 6,562 `wide5` tests, and 5,633 of 5,911 `wide6` tests pass. `blind3` moves to 2,430 of 3,118.
- Classes on API 67 and later run plain SOQL and DML in user mode. Access refusals use the org's errors, and custom metadata access follows permission sets.
- Required lookup filters are enforced. Standard duplicate rules back `FindDuplicates`, and dynamic SOQL rejects unknown objects and columns.
- Files get owner links, publish status, checksums, and feed sharing. `Integer.valueOf` and `Double.valueOf` keep null objects, and widened `Iterable` values keep their original type.
- `scripts/literal-audit.py` finds string literals that transpilation altered.
- Remaining gaps: `Datetime.now()` has whole-second precision, and lookup filters with date criteria are skipped.

## Coverage-16

- `cursor/moxygen-coverage-16-3b68`: flows, events, record metadata, and stricter conversions. Local coverage NUnit: 1,048. 3,059 of 3,072 default tests, 6,314 of 6,562 `wide5` tests, and 5,664 of 5,911 `wide6` tests pass. `blind3` moves to 2,433 of 3,118.
- After-save flows run in bulk. Process Builder processes, event waits, orchestration background steps, and collection filter and sort processors run. `EventBus.publishWithAccessLevel` counts DML.
- Saved records get Ids clear of the fake Ids tests use. `AggregateResult` acts as an `SObject`, and custom address fields have country and state picklists.
- `Math.cbrt`, `Double.valueOf`, unicode regex folding, JSON number parsing, and `FormulaEval` division by zero follow the org. Async jobs from `@TestSetup` run at the end of setup.
- Remaining gaps: `Datetime.now()` has whole-second precision, and flows lack screens and timed waits.

## Coverage-17

- `cursor/moxygen-coverage-17-3b68`: stricter assertions and platform API behavior checked against the org. Local coverage NUnit: 1,670. 3,059 of 3,072 default tests, 2,006 of 2,081 `wide3` tests (up from 1,979), 4,901 of 5,213 `wide4` tests (up from 4,797), and 6,314 of 6,562 `wide5` tests pass. 348 of 401 platform API probes match the org, up from 147.
- Failed assertions can no longer be caught, compare strings case-sensitively, and use the org's messages. `String.join` and `String.valueOf` print booleans, doubles, and dates as the org does.
- `Crypto` supports AES-CBC aliases and AES256-GCM. HTTP callouts, cursors, savepoints, `Test.setCreatedDate`, `PageReference`, and the Visualforce controllers follow the org's checks.
- Async jobs keep their user, expired and namespaced permissions are honored, and numeric fields keep their precision. Event-triggered flows see `EventBus.TriggerContext`. Quote totals and syncing are approximated.
- Life Sciences objects, `AppMenuItem`, and `ContentWorkspaceDoc` are available. `ContentDocumentLink` requires both ids, and `QueryLocator` rows reject reads of unqueried fields.
- 192 of 213 language and standard library probes match the org, up from 149. `+=` on a null string writes `null`, dividing a Double by zero throws, `List.add(index, x)` requires an existing index, and adding or removing during iteration is fatal. `String.escapeSingleQuotes` escapes backslashes, and malformed JSON and regex errors use the org's wording.
- `ContentNote` is backed by `ContentDocument` and `ContentVersion` records. Health Cloud Account fields appear when code uses them, and activity and attachment child relationships resolve. Service, campaign, feed, and email objects get org-observed defaults, derived fields, and integrity rules.
- DML enforces more text lengths, rejects custom lookups to missing records, and blocks deleting accounts with cases or won opportunities. `Database.convertLead` counts as one DML statement. Picklist `ORDER BY` follows the defined order, and `FORMAT()` works over aggregates.
- Muting permission sets work inside permission set groups, and permission inserts enforce dependency and duplicate rules. Collections created in Apex keep their declared type, so invalid narrowing casts fail. `UserRecordAccess` requires its filters.
- `merge` keeps the master's fields and stores `MasterRecordId`. Deleting a parent clears self-lookups, and undelete restores them. Upsert by external id, `ROLLUP` and `CUBE` ordering, `TYPEOF`, date functions, and fixed SOSL results follow the org.
- `Datetime.now()` has millisecond precision and saved values drop to whole seconds. Custom metadata fields omitted from a record take their defaults, and futures called from async jobs during `Test.stopTest()` stay queued.
- 451 of 518 collection, access, and class probes match the org, up from 226. `Map.keySet()` is a live view, Minimum Access and Standard User follow the org's setup permissions, initializers run in source order, and `JSON.deserialize` rejects values read into `Object`.
- `TYPEOF` returns `Name` rows from `ELSE`, `Birthdate` literals ignore the year, and an overall SOSL `LIMIT` is shared across objects. Triggers raise `SELF_REFERENCE_FROM_TRIGGER`, failed inserts clear Ids, and partial DML retries after before-trigger errors.
- DML and triggers: `(Name)` casts on member chains, `Name` parents for Note and Attachment, org-matched validation of relationship references without an Id, per-type ordering in mixed DML, partial DML retries, stack frames in trigger exceptions, and before-trigger changes kept off the caller's record.
- `scripts/check.sh golden` replays 3,648 recorded org results offline; `scripts/org-eval.py --record` adds more.
- String escaping (HTML entities, ECMAScript, XML, octal Java escapes), `stripHtmlTags`, character index errors, strict `Date.parse`/`Datetime.parse`/`Date.valueOf`, and locale-style `Datetime.format()` and `formatLong()`, with the JDK format before API 45.0.
- Async Apex: future and batch call restrictions, queueable chain depth and delays, `AsyncInfo`, batch chunking, per-phase limits and job status, cron validation, and scheduled jobs in tests. Formula `NOW()`/`TIMENOW()` clocks and custom metadata number scale.
- Stack traces recover Apex line numbers. Partial DML retries after validation failures, auto-numbers roll back, callers see original values during after triggers, over-long text is refused before triggers, unknown owners fail, and trigger exceptions fail only their chunk in partial DML.
- Subclass initializer order, per-object user-mode errors, User required fields, strict JSON coercion in user classes, exception traces and causes, null String arguments, regex replacement errors, and date rollover.
- Java regex semantics for `Pattern` and `String.replaceAll`: ASCII `\w`/`\d`/`\s`, `\h`/`\v`/`\R`, ASCII-only `(?i)`, nested and intersected classes, Unicode properties, named group order, and Matcher errors. `SelectOption` setters and text, Id hash codes, and invalid email fields.
- Golden replay runs in parallel, and `scripts/integrate.sh` applies a batch from another worktree.
- `Dom`, `XmlStreamReader`, and `XmlStreamWriter` run on a dedicated parser that follows the org: whitespace and entity text nodes, dropped CDATA in `Dom`, `insertBefore` sharing nodes, generated `ns0` prefixes, split text events, and kXML and StAX error messages.
- Subclass initializers run before `super()` arguments, negative Decimal scales are kept, and JSON truncation errors and top-level and collection coercion match the org.
- Async job order in tests, refused callouts from jobs that disallow them, the flex queue, platform event retries and callbacks, `Test.invokeContinuationMethod`, and stricter mocks and stubs.
- Trigger depth messages, `$RecordType` in validation rules, more formula functions and picklist handling, `recalculateFormulas` errors, and record type and dependent picklist enforcement.
- `Blob` text and hash codes, `Messaging.sendEmail` validation and `EmailException` details, email message defaults and `toString()`, and formulas and formatting in email merge fields.
- Custom field and object describe flags, geolocation describe, `Type` resolution and `newInstance`, platform cache validation, custom setting and custom metadata rules, and SOQL and DML limit counting.
- `break` inside `switch` leaves the loop, operator expressions in `String.valueOf`, null handling in compound assignment and conditions, stricter numeric casts, value-based `Set<SObject>`, and more accurate stack traces.
- `Limits.getHeapSize()` reports a growing estimate, the org URL uses a `.my.salesforce.com` host, and notification types from metadata carry their audit and channel fields.
- Custom-object inserts keep defaults off the caller's record, formula fields read the value the record holds, and dynamic SOQL rejects invalid queries with org messages.
- `ApexPages` messages and redirects, `StandardSetController` filters, REST headers, `Site` defaults, JWT and `UserManagement`, approval errors, `Test.loadData` validation, `stripInaccessible` copies, and locale date formatting.
- Queried records list fields in select order with an implicit `Id` last, subquery rows carry their foreign key, unselected formulas stay hidden, the running user has its required fields, and `Page.Name` URLs are lowercase. `scripts/quick.sh` runs a few coverage test classes quickly.
- User administration permissions: non-admins cannot edit other users, groups, or group members, users cannot deactivate themselves, and user-mode writes to permission sets and roles need the matching permission.
- File access by ownership, links, and library membership, file validation and file types, API-version-gated fields, metadata-driven quick actions, stricter flow inputs, invocable actions, metadata deploys and search, ConnectApi equality, and time zone abbreviations and legacy ids.
- Unset checkboxes read as false, SOQL rejects unknown relationships, unresolved binds, and ungroupable fields, `recalculateFormulas` fills unqueried formulas, and record text leaves out related records.
- More standard record rules: date and number ranges, contract and order activation, required links on assets, roles, partners, and line items, standard prices before custom ones, email addresses and API names, month-end contract terms, and defaults such as `PushCount`.
- SOQL: parents in collection initializers, unknown parent columns and dotted binds, empty addresses, `FIELDS(STANDARD)` order, field order of parents and deserialized records, semi-join and relationship limits, and Unicode `ORDER BY` collation.
- Numbers: `Decimal.round` returns Long, overflow wrapping and saturation, `Math` domain and null errors, stricter parsing, cross-type `equals`, and `Decimal.hashCode`.
- Security: permission dependencies, Modify All Data for non-admins, `stripInaccessible` over related records, `UserRecordAccess` limits, manual share validation, role hierarchy access, and secured query messages.
- FormulaEval supports the functions Salesforce accepts there (BR, INITCAP, PI, TRUNC, UNIXTIMESTAMP, FROMUNIXTIME, trigonometry, DISTANCE, encodings and more), keeps decimal scale and surrounding whitespace, renders typed template values, and reports Salesforce's validation and evaluation errors.
- `scripts/org-eval.py` accepts snippets that declare members, caches and records values that start with a bracket, and runs large cached batches in parallel.
- SOQL and DML: unqueried fields on related rows, bind type checks, IN lists with null and date literals, UserRecordAccess relationships, FIELDS(STANDARD) gaps, campaign hierarchy costs, required fields, delete restrictions, cascades and undelete rules.
- Strings, dates and collections: whitespace, case and null arguments, ICU-style String.format, date formatting and zone names, Double and NaN handling, collection hash codes, mixed numeric sorting and cross-type Map.equals.
- Async Apex and events: AsyncOptions, job names, cron, async call limits, rollback of jobs, cursors and QueryLocator iterators, platform event DML and rollback in tests, and object-level permission dependencies.
- Projects that declare `externalSharingModel` build again, and `EntityDefinition` reports the declared model.
- A null `List<SObject>`, such as an empty `getSObjects` result, stays null when assigned to a typed list.
- `without sharing` code can add versions to, update and delete other users' files, and adding a version to an invisible file reports the org's cross-reference error.
- `scripts/org-eval.py` saves comparisons, reruns earlier mismatches, samples new matches to record and lists known gaps. `scripts/check.sh lean` skips the duplicate coverage run, and corpus reports show generated support code that failed to compile.
- Describe metadata for 673 standard objects, 3,243 fields and 1,417 child relationships, more describe accessors, and org-matching record types and picklist labels.
- DMLOptions, field truncation, assignment rule headers, upsert key validation, and the text and JSON forms of DML results follow the org.
- SObject JSON deserialization coerces field values and raises the org's errors. Decimal equality in collections is scale-sensitive, and enum, safe-navigation and cast edge cases match the org.
- Triggers: read-only trigger collections, more self-reference checks, validation before triggers run, addError rules, rollups after undelete, and bulk merge with rollback.
- Test APIs: fixed search results, loadData validation and computed fields, runAs checks and more stub types. The flaky userChecks test is now deterministic.
- Rows that break several rules report the error the org reports first, and more phone, fax and website fields enforce their length.
- `scripts/org-eval.py --mask-ids` compares and records messages that quote record Ids.
- DML validation errors follow the org's order, and more standard fields enforce their lengths.
- SOQL, SOSL and address fields, casts, operators, JSON, uncatchable limit errors, callouts, cache, custom settings and custom metadata follow recorded org behavior.
- SOQL, SOSL and address fields, casts, operators, JSON, uncatchable limit errors, callouts, cache, custom settings and custom metadata follow recorded org behavior.
- A null Set bound in inline SOQL matches null values, dynamic SOQL rejects List<Object> binds, and empty collections work with date functions.
- `scripts/org-eval.py --project` evaluates and records probes that use custom metadata, triggers and helper classes.
- SObject put, isSet, putSObject, getSObject, clone and Formula.recalculateFormulas follow the org, and custom objects get more upsert, uniqueness and lookup checks.
- System, Url, Crypto, EncodingUtil, Compression, BusinessHours and Messaging follow recorded org behavior, and inbound MIME email is parsed.
- String.valueOf formats leftover and dynamic arguments like Apex, and inline COUNT() rejects OFFSET.
- `scripts/corpus-pick.sh` reruns only projects whose source matches a pattern, and `scripts/corpus-known.txt` lists failures already investigated. `scripts/corpus-rebase.sh` folds newer results into a baseline, and `scripts/org-eval.py` accepts `--local`, `--brief`, and `MOXYGEN_ORG_CACHE`.
- Remaining gaps: Decimal division keeps 28 digits where the org keeps 33. Formula `NOW()` stays at whole seconds. `FeatureManagement`, `Site`, `Network`, cache partitions, certificates, and approval locks are still approximations.

## Next slice

Unseen projects pass between about 40% and 80% of their tests, depending on the set, so more varied corpora are the main source of fixes. Managed-package label namespaces remain missing. Holiday association stays metadata-only because Salesforce does not document an Apex-queryable Holiday-to-BusinessHours junction. Business processes and compact layout assignment remain unloaded. DML still accepts a picklist value that a record type does not assign.

## Compatibility probes

`scripts/probe.sh [dir] [--report out.json] [--strict]` runs the independent cases in `apex/probes/<area>` and reports transpile, compile, and runtime failures. The expectations were checked against a live Salesforce org. Probes are outside CI. The first run on `cursor/moxygen-coverage-6-3b68` passed 234 of 281.
After the fixes on that branch, 279 of 281 pass. The two remaining cases need nullable primitives.

`scripts/corpus.sh` runs `moxygen-sharp check` over eight pinned open-source Apex projects. On `88d9f01`, 114 of 436 files compiled cleanly. Name resolution raised that to 204.

`scripts/org-check.sh [dir]` runs the probes in a Salesforce org through check-only deploys and compares the results with the local run. It reads `SF_INSTANCE` and `SF_ACCESS_TOKEN`, or `SF_TARGET_ORG`. On `88d9f01`, 278 of 281 probes agreed with the org. The two local-only failures need nullable primitives, and one probe used the reserved identifier `Outer`, which has been renamed.

`apex/probes2` holds 522 harder probes. Of the 446 that need no metadata, 294 agreed with the org, 118 failed only locally, 9 failed only in the org, and 25 failed in both. The org showed that delete and undelete triggers receive every record of a statement in one call, so only inserts, updates, and upserts are chunked.

On `cursor/moxygen-coverage-8-3b68`, 300 of 436 corpus files compile cleanly.

`scripts/corpus.sh --run` drops files that fail to compile, along with their dependents, and runs the remaining tests. On `cursor/moxygen-coverage-8-3b68`, 222 of 3,072 tests were runnable and 105 passed.

`scripts/corpus.sh --set` selects other project sets. `validation` (8 projects), `wide` (38), `wide2` (73), `wide3` (80), and `wide4` (80) guide fixes. `blind` (12), `blind2` (40), and `blind3` (40) report only totals and are not used to guide fixes.

On `cursor/moxygen-coverage-9-3b68`, 3,042 of 3,072 default tests and 1,873 of 1,948 `wide` tests pass. Earlier on that branch, 821 of 908 `validation` tests passed (up from 129), 2,018 of 2,283 `wide2` tests passed, about 93% of `wide3` tests passed, 351 of 853 `blind` tests passed (up from 89), and 773 of 1,040 `blind2` tests passed. After the numeric repairs and `wide4` fixes, 4,167 of 5,213 `wide4` tests passed (up from 2,437) and 2,020 of 3,118 `blind3` tests passed (up from 1,604).
