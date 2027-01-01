# Formula engine

moxygen-sharp evaluates custom formula fields with [sformula](https://github.com/stomita/sformula) 5.0.1 instead of a hand-written Salesforce formula evaluator.

## Why this library

There is no C# Salesforce formula library on NuGet. The candidates were:

- Salesforce `com.salesforce.formula:formula-engine` (BSD-3). Official, but it is a Java library that needs host hooks, a type system, and a formula context before it can run.
- Formulon 6.25.6 (MIT). A coordinator spike showed it can evaluate many coverage formulas, but blank `CASE` throws, blank number arithmetic throws, and number results are not rounded to the field scale. Those gaps would break the current coverage tests.
- `cesarParra/expression` (MIT, Apex). A formula-like language, not the Salesforce formula-field engine. General expressions do not include `ISNULL`.
- `stomita/sformula` 5.0.1. JavaScript library for Salesforce formulas. It accepts `blankAsZero`, `returnType`, and `scale`, and a local spike evaluated every current `CoverageFormula__c` formula, including blank `CASE`, `TEXT`, `ISNULL`, and `Price__c / Qty__c` rounded to scale 2.

sformula is the existing engine that can keep the current formula coverage tests passing. Hosting the JavaScript bundle inside the .NET runtime is simpler than standing up the Java engine or transpiling an Apex formula language that is not Salesforce formula fields.

## License

sformula declares MIT in `package.json`. The GitHub repository does not ship a LICENSE file. The vendored copy lives under `third_party/sformula` and is unmodified.

The runtime hosts that bundle with [Jint](https://github.com/sebastienros/jint) 4.4.1, which is BSD-2-Clause. Both licenses are compatible with this MIT repository.

## Adapter behavior

`FormulaRuntime` still owns formula field reads and query apply. The adapter:

- Builds sformula `inputTypes` from the object's schema, including picklist and multipicklist types.
- Adds nested object types for parent-relationship paths such as `Account.Name` and `Account__r.Name`. Single-target lookups use that target object's fields. Polymorphic lookups such as Task or Event `What` and `Who` union the fields of every referenced target so formulas such as `What.Name` and `Who.Email` can compile. A later path segment can name one lookup target, such as `What.Account.Name`, `What.Opportunity.StageName`, or `Who.Contact.Email`. That type qualifier limits the remaining path to that object's fields. A type-specific field that exists on only some targets, such as `What.BillingCity` or `Who.Company`, is also declared so the formula can compile.
- Loads the related record through the lookup or relationship name and supplies those values to sformula as nested context objects, for example `{ "Account__r": { "Name": "Acme" } }`. Custom lookup ids that come back from SOQL as strings are resolved before that load. For a polymorphic lookup, the adapter loads the related record when the lookup id identifies one of the declared target types, then reads fields from that record's actual type. When the next path segment names the related record's type, the adapter treats that segment as a type qualifier and continues on the same record, so `What.Account.Name` returns the Account name when `WhatId` points at an Account. When that same segment is a relationship on the related record, such as Opportunity `Account`, the adapter follows the relationship instead. A type-specific field evaluates when the related record has that field and stays blank when the related record is a different type.
- Adds nested object types and context values for `$User`, `$Label`, `$Organization`, `$Profile`, `$UserRole`, and `$Setup`. `$User` uses the current user the runtime already exposes through `UserInfo`, including `FirstName`, `LastName`, and `Id`. `$Label` uses the custom labels already compiled into the generated `Label` class. `$Organization`, `$Profile`, and `$UserRole` use the Organization, Profile, and UserRole records the runtime already seeds or stores, keyed by `UserInfo.getOrganizationId()`, `UserInfo.getProfileId()`, and `UserInfo.getUserRoleId()`. `$Setup` reads hierarchy custom setting rows already stored as custom-object records, such as `CoverageSetting__c`. The adapter passes these as sformula context, for example `{ "$User": { "FirstName": "Local" }, "$Label": { "CoverageGreeting": "Hello coverage" }, "$Organization": { "Name": "Moxygen Sharp" }, "$Profile": { "Name": "System Administrator" }, "$Setup": { "CoverageSetting__c": { "Flag__c": "On" } } }`. When the current user has no role, `$UserRole` is supplied as `null` and role fields stay blank. When no custom setting row is stored, `$Setup` fields stay blank.
- Merges stored `$Setup` rows by owner when `SetupOwnerId` or `Name` identifies the current user, profile, or organization. A user value overrides a profile value, and a profile value overrides an organization value. If the runtime stored a single unlabeled custom setting row, that row is used. The schema catalog does not record `customSettingsType`, so `$Setup` treats a referenced `__c` object as a stored custom setting. List custom settings are not a separate store.
- Treats a missing custom label as blank. The adapter still declares the referenced `$Label` property so sformula can evaluate the formula, and supplies `null` for that label. Text results stay null, matching formula blank behavior.
- Passes `formulaTreatBlanksAs` as `blankAsZero`.
- Passes the field return type and, when the field scale is greater than zero, that scale so number results are rounded.
- Treats a formula that sformula cannot parse or evaluate as unsupported. Unsupported formulas stay null unless a stored value is already present.
- When the related record is missing, supplies `null` for that relationship in the sformula context. sformula then treats the related fields as blank: text results are null, and numeric blanks follow the formula field's treat-blanks setting. This matches Salesforce formula behavior for an empty parent lookup. A missing polymorphic lookup, a type qualifier that does not match the related record, and a type-specific field on a different target type all stay blank the same way.
- Evaluates `TODAY()`, `NOW()`, and `TIMENOW()` from the same runtime clock `Date.today()` and `Datetime.now()` already use. `Date.today()` is the current date in the user's time zone from `UserInfo.getTimeZone()`, matching Salesforce `TODAY()`. `NOW()` is the current UTC datetime from `Datetime.now()`. `TIMENOW()` is the current GMT time from `Datetime.now().timeGmt()`. The adapter rewrites `TODAY()`, `NOW()`, and `TIMENOW()` at evaluation time to `DATEVALUE`, `DATETIMEVALUE`, and `TIMEVALUE` literals from that clock, so a cached formula definition cannot freeze the host JavaScript clock. `Test.setCreatedDate` still sets a record `CreatedDate` and does not freeze this clock. There is no separate fixed test clock.

sformula is case-sensitive. The adapter rewrites function names to uppercase and field, relationship, `$User`, `$Label`, `$Organization`, `$Profile`, `$UserRole`, and `$Setup` names to their API names before evaluation, so Salesforce formulas that differ only by case still evaluate, including `$user.firstname`, `$label.coveragegreeting`, `$organization.name`, `$setup.coveragesetting__c.flag__c`, `today()`, and `timenow()`. Other global variables such as `$Api`, `$System`, `$Permission`, and namespaced labels are not provided.

## Roll-up summary fields

Roll-up summary fields are aggregate fields, not sformula expressions. There is no C# Salesforce roll-up library that fits this in-memory database. DLRS and LREngine are Apex packages that write back to a Salesforce org, and REST clients such as NetCoreForce only call a live Salesforce API. The runtime therefore aggregates child records directly from the mock data store.

`RollupRuntime` reads Salesforce Summary metadata: `summaryOperation`, `summaryForeignKey`, `summarizedField`, and a simple equals `summaryFilterItems` entry. COUNT, SUM, MIN, and MAX follow Salesforce blank handling: COUNT and SUM return 0 when no matching children exist, SUM treats blank child numbers as zero, and MIN and MAX ignore blank child values and return blank when no usable child value exists. Deleted children are excluded. The parent value is recomputed whenever a formula or field read, or a query apply, needs it, so child insert, update, delete, and undelete are visible on the next parent read. Formula fields on the parent can reference those roll-up values the same way they reference other number or date fields.
