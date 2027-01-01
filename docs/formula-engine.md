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
- Passes `formulaTreatBlanksAs` as `blankAsZero`.
- Passes the field return type and, when the field scale is greater than zero, that scale so number results are rounded.
- Treats a formula that sformula cannot parse or evaluate as unsupported. Unsupported formulas stay null unless a stored value is already present.
- Leaves relationship formulas unsupported unless the related values are already on the record context.

sformula is case-sensitive. The adapter rewrites function names to uppercase and field names to the object's API names before evaluation, so Salesforce formulas that differ only by case still evaluate. `$User`, `$Label`, and other global variables are not provided.
