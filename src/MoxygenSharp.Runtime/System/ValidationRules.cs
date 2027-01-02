namespace Apex.System;

public static class ValidationRuleRuntime
{
    public const string StatusCode = "FIELD_CUSTOM_VALIDATION_EXCEPTION";

    private static readonly Dictionary<string, List<Rule>> Rules = new(StringComparer.OrdinalIgnoreCase);

    private sealed class Rule
    {
        public string ObjectName;
        public string Name;
        public string Condition;
        public string Message;
        public string DisplayField;
        public FormulaDefinition Definition;
    }

    public static void Register(string objectName, string name, bool active, string condition, string message, string displayField)
    {
        if (string.IsNullOrWhiteSpace(objectName))
        {
            return;
        }

        RecordTypeCatalog.ImplyPersonAccounts(active, condition);
        if (!Rules.TryGetValue(objectName, out var rules))
        {
            rules = new List<Rule>();
            Rules[objectName] = rules;
        }

        rules.RemoveAll(rule => string.Equals(rule.Name, name, StringComparison.OrdinalIgnoreCase));
        if (active)
        {
            rules.add(new Rule { ObjectName = objectName, Name = name, Condition = condition, Message = message ?? string.Empty, DisplayField = displayField });
        }
    }

    internal static bool HasRules(List<SObject> records) =>
        records != null && records.Any(record => For(record) != null || Wide7BCompat.HasFilters(record) || FieldConstraints.Applies(record) || DataCompatRuntime.HasRequired(record));

    private static List<Rule> For(SObject record) =>
        record?.ApiName != null && Rules.TryGetValue(record.ApiName, out var rules) && rules.Count > 0 ? rules : null;

    // Captures prior values before triggers run, then validates between the
    // before-triggers and the save.
    internal sealed class Batch
    {
        private readonly List<SObject> records;
        private readonly string operation;
        private readonly bool[] inserting;
        private readonly SObject[] prior;
        private readonly HashSet<int> rejected = new();
        private readonly FieldConstraints.Batch constraints = new();

        public Batch(List<SObject> records, string operation)
        {
            this.records = records;
            this.operation = operation;
            inserting = new bool[records.Count];
            prior = new SObject[records.Count];
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                inserting[i] = operation == "insert" || (operation == "upsert" && record?.Id == null);
                if (!inserting[i] && record?.Id != null && (For(record) != null || Wide7BCompat.HasFilters(record) || FieldConstraints.Applies(record)))
                {
                    SObject stored = null;
                    try
                    {
                        stored = LocalDatabase.GetById(record.Id);
                    }
                    catch (global::System.Exception)
                    {
                    }

                    prior[i] = stored == null ? null : stored.CopyRecord();
                }
            }
        }

        public List<T> Save<T>(List<SObject> batch, bool allOrNone, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
        {
            var failures = new List<Database.Error>[batch.Count];
            var exception = new DmlException();
            string firstMessage = null;
            for (var i = 0; i < batch.Count; i++)
            {
                var errors = Evaluate(i);
                if (errors.Count == 0)
                {
                    continue;
                }

                failures[i] = errors;
                rejected.Add(i);
                if (allOrNone)
                {
                    var id = inserting[i] ? null : batch[i].Id?.ToString();
                    exception.AddDmlError(i, id, errors[0]);
                    firstMessage ??= Capitalize(operation) + " failed. First exception on row " + i +
                        (id == null ? string.Empty : " with id " + id) + "; first error: " + errors[0].statusCode + ", " +
                        errors[0].message + ": [" + string.Join(", ", errors[0].getFields()) + "]";
                }
            }

            if (firstMessage != null)
            {
                exception.setMessage(firstMessage);
                throw exception;
            }

            for (var i = 0; i < batch.Count; i++)
            {
                if (inserting[i] && !rejected.Contains(i) && batch[i] != null && batch[i].Id == null && !batch[i].hasErrors())
                {
                    FieldConstraints.AssignAutoNumbers(batch[i]);
                }
            }

            if (rejected.Count == 0)
            {
                return handler(batch, allOrNone);
            }

            var accepted = Accepted(batch);
            var saved = accepted.Count == 0 ? new List<T>() : handler(accepted, allOrNone);
            var results = new List<T>();
            var cursor = 0;
            for (var i = 0; i < batch.Count; i++)
            {
                results.add(failures[i] != null ? new T { success = false, errors = failures[i] } : saved[cursor++]);
            }

            return results;
        }

        public List<SObject> Accepted(List<SObject> list) =>
            list == null || rejected.Count == 0 ? list : new List<SObject>(list.Where((_, i) => !rejected.Contains(i)));

        public List<SObject> AcceptedSubset(List<SObject> subset) =>
            rejected.Count == 0 ? subset : new List<SObject>(subset.Where(record => !rejected.Any(i => ReferenceEquals(records[i], record))));

        private List<Database.Error> Evaluate(int index)
        {
            var errors = new List<Database.Error>();
            var record = records[index];
            if (record == null || record.hasErrors())
            {
                return errors;
            }

            if ((DataCompatRuntime.CheckRequired(record, inserting[index]) ?? (inserting[index] ? DuplicateRuleRuntime.CheckBatch(record, records, index) : Wide9BCompat.CheckReportsTo(record, records, inserting, index))) is { } missing) { errors.add(missing); return errors; }
            if ((inserting[index] || prior[index] != null) && Wide7BCompat.CheckFilters(record, prior[index]) is { } filtered) return filtered;
            if (FieldConstraints.Applies(record) && (inserting[index] ? record.Id == null : prior[index] != null))
            {
                errors = constraints.Check(record, prior[index]);
                if (errors.Count > 0)
                {
                    return errors;
                }

                errors = EvaluateRules(index);
                if (errors.Count == 0)
                {
                    constraints.Accept(record, prior[index]);
                }

                return errors;
            }

            return EvaluateRules(index);
        }

        private List<Database.Error> EvaluateRules(int index)
        {
            var errors = new List<Database.Error>();
            var record = records[index];
            var rules = For(record);
            if (rules == null || record.hasErrors())
            {
                return errors;
            }

            SObject current;
            if (inserting[index])
            {
                if (record.Id != null)
                {
                    return errors;
                }

                current = Merge(record, null);
            }
            else
            {
                if (prior[index] == null)
                {
                    return errors;
                }

                current = Merge(record, prior[index]);
            }

            Wide4CDerived.Derive(current);
            if (StandardRecordDefaults.Handles(current))
            {
                if (inserting[index]) StandardRecordDefaults.Defaults(current);
                StandardRecordDefaults.Derive(current, record, inserting[index]);
            }
            foreach (var rule in rules)
            {
                rule.Definition ??= FormulaRuntime.CompileValidation(record.ApiName, rule.Name, rule.Condition);
                if (FormulaRuntime.ValidationFails(rule.Definition, current, prior[index]))
                {
                    var error = new Database.Error { message = rule.Message, statusCode = StatusCode };
                    if (!string.IsNullOrWhiteSpace(rule.DisplayField))
                    {
                        error.AddField(rule.DisplayField);
                    }

                    errors.add(error);
                }
            }

            return errors;
        }

        private static SObject Merge(SObject incoming, SObject stored)
        {
            var merged = stored == null ? SchemaCatalog.NewSObject(incoming.ApiName) : stored.CopyRecord();
            var fields = incoming.getSObjectType()?.getDescribe()?.fields?.getMap();
            foreach (var pair in incoming.getPopulatedFieldsAsMap())
            {
                var describe = fields?.get(pair.Key)?.getDescribe();
                if (stored != null && describe != null && !describe.SchemaUpdateable)
                {
                    continue;
                }

                merged.put(pair.Key, pair.Value);
            }

            if (stored == null)
            {
                // System fields are populated before custom validation runs.
                var now = Datetime.now();
                var user = UserInfo.getUserId();
                Default(merged, "CreatedDate", now);
                Default(merged, "LastModifiedDate", now);
                Default(merged, "SystemModstamp", now);
                Default(merged, "CreatedById", user);
                Default(merged, "LastModifiedById", user);
                if (fields?.get("OwnerId") != null)
                {
                    Default(merged, "OwnerId", user);
                }
            }

            return merged;
        }

        private static void Default(SObject record, string field, object value)
        {
            if (record.GetStoredField(field) == null)
            {
                record.put(field, value);
            }
        }

        private static string Capitalize(string value) => char.ToUpperInvariant(value[0]) + value.Substring(1);
    }
}
