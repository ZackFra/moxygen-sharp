# Standard object schema

## Built-in catalog

`third_party/salesforce-schema/catalog.txt` describes about 3,800 standard Salesforce objects:
fields, types, lookup targets, child relationships, key prefixes, picklist values and basic
flags. `scripts/build-schema-catalog.py` builds it from the MIT-licensed
[sf-doc-to-json](https://github.com/sf-explorer/sf-doc-to-json) and
[salesforce-key-prefixes](https://github.com/vladimyr/salesforce-key-prefixes) repositories.
Share, History, Feed and ChangeEvent companions are derived on demand.

The catalog is embedded in the runtime and the transpiler and is parsed one object at a time.

- The transpiler generates C# classes (`MoxygenCatalogObjects.cs`) only for catalog objects a
  project uses, plus objects reached through relationships the project reads.
- The runtime registers any other catalog object the first time it is looked up, for example
  through `Type.forName` or dynamic SOQL. `Schema.getGlobalDescribe()` lists the built-in
  objects and those the project uses.
- Hand-written runtime objects stay authoritative. Catalog fields they lack are added as
  accessors when a project uses those fields.
- When an object shares its name with a System type or a user class, the generated class is
  named `<Object>SObject`. Use `Schema.<Object>` in Apex to reach it. For static System classes
  such as `Site`, a bare name in a type position also works.
- Create, update and delete flags are recorded but the runtime does not enforce them.

## Per-project schema file

Put `moxygen-schema.json` in the source directory or beside `sfdx-project.json`, or point
`MOXYGEN_SCHEMA` at a file. It adds managed-package objects, edition-specific objects and
extra fields.

```json
{
  "version": 1,
  "objects": {
    "MyEditionObject": {
      "keyPrefix": "9zz",
      "fields": {
        "Name": "string",
        "Score": { "type": "double" },
        "Stage": { "type": "picklist", "picklistValues": ["Open", "Closed"] },
        "AccountId": { "type": "reference", "referenceTo": ["Account"] }
      },
      "childRelationships": [
        { "relationshipName": "Lines", "childSObject": "MyEditionLine", "field": "ParentId" }
      ]
    },
    "pkg__Gadget__c": { "fields": { "pkg__Weight__c": { "type": "double" } } }
  }
}
```

Types are Salesforce describe types or metadata types. Project metadata wins over the file
for custom fields. Export a file from an org with read-only describe calls:

```sh
SF_TARGET_ORG=my-org scripts/export-schema.py --namespace pkg
SF_TARGET_ORG=my-org scripts/export-schema.py --objects 'WorkOrder*' --missing
```

The export includes org-specific names and picklist values unless `--standard-only` and
`--no-picklists` are given.

## Inference from metadata

Standard objects and fields that appear only in `objects/<Object>/`, permission sets or
profiles are added when the catalog lacks them. A declared `<type>` is used when present.
Otherwise the type is guessed from the name (`Is*`, `*Date`, `*Id`, `*Amount`, `*Count`,
and so on) and defaults to text.
