using Apex.System;

namespace ConnectApi;

public class ConnectApiException : Apex.System.Exception
{
    public ConnectApiException() { }
    public ConnectApiException(string message) : base(message) { }
}

public class PicklistValue : Wide18CValue
{
    public AbstractPicklistValueAttributes attributes { get; set; }
    public string label { get; set; }
    public Apex.System.List<int> validFor { get; set; }
    public string value { get; set; }
}

public abstract class AbstractPicklistValueAttributes : Wide18CValue
{
    public PicklistAttributesValueType picklistAtrributesValueType { get; set; }
}

public enum PicklistAttributesValueType
{
    CaseStatus, LeadStatus, OpportunityStage, Standard, WorkStepStatus
}

public class PicklistValues : Wide18CValue
{
    public Apex.System.Map<string, int> controllerValues { get; set; }
    public PicklistValue defaultValue { get; set; }
    public string url { get; set; }
    public Apex.System.List<PicklistValue> values { get; set; }
}

public class PicklistValuesCollection : Wide18CValue
{
    public Apex.System.Map<string, PicklistValues> picklistFieldValues { get; set; }
}

public static class RecordUi
{
    public static PicklistValuesCollection getPicklistValuesByRecordType(string objectApiName, string recordTypeId)
    {
        Wide18CValue.CheckPicklistArgs(objectApiName, recordTypeId);
        if (string.IsNullOrWhiteSpace(objectApiName) || !SchemaCatalog.Contains(objectApiName))
        {
            throw new ConnectApiException("Invalid object API name: " + objectApiName);
        }

        var recordType = RecordTypeCatalog.Find(objectApiName, recordTypeId) ?? Wide18CValue.Master(objectApiName, recordTypeId);
        if (recordType == null)
        {
            throw new ConnectApiException("Invalid record type id: " + recordTypeId);
        }

        var collection = new PicklistValuesCollection
        {
            picklistFieldValues = new Apex.System.Map<string, PicklistValues>()
        };

        var describe = SchemaCatalog.GetType(objectApiName).getDescribe();
        foreach (var pair in describe.fields.getMap())
        {
            var field = pair.Value.getDescribe();
            if (field.getType() is not (DisplayType.PICKLIST or DisplayType.MULTIPICKLIST))
            {
                continue;
            }

            collection.picklistFieldValues.put(field.getName(), ValuesFor(objectApiName, recordType, field));
        }

        return collection;
    }

    private static PicklistValues ValuesFor(string objectApiName, RecordTypeDef recordType, DescribeFieldResult field)
    {
        var entries = field.getPicklistValues();
        var assigned = RecordTypeCatalog.PicklistFor(recordType, field.getName());
        var values = new Apex.System.List<PicklistValue>();
        PicklistValue defaultValue = null;
        var dependent = field.isDependentPicklist();

        if (assigned == null)
        {
            foreach (var entry in entries)
            {
                var item = ToPicklistValue(entry.getValue(), entry.getLabel(), dependent ? field.ValidForIndexes(entry.getValue()) : null);
                values.add(item);
                if (entry.isDefaultValue())
                {
                    defaultValue = item;
                }
            }
        }
        else
        {
            foreach (var assignedValue in assigned.Values ?? Array.Empty<RecordTypePicklistValue>())
            {
                var match = FindEntry(entries, assignedValue.Value);
                if (match == null)
                {
                    continue;
                }

                var item = ToPicklistValue(match.getValue(), match.getLabel(), dependent ? field.ValidForIndexes(match.getValue()) : null);
                values.add(item);
                if (assignedValue.Default)
                {
                    defaultValue = item;
                }
            }
        }

        return new PicklistValues
        {
            controllerValues = dependent ? field.ControllerValueIndexes() : new Apex.System.Map<string, int>(),
            defaultValue = defaultValue,
            url = "/services/data/v66.0/ui-api/object-info/" + objectApiName + "/picklist-values/" + recordType.Id + "/" + field.getName(),
            values = values
        };
    }

    private static Schema.PicklistEntry FindEntry(Apex.System.List<Schema.PicklistEntry> entries, string value)
    {
        foreach (var entry in entries)
        {
            if (string.Equals(entry.getValue(), value, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private static PicklistValue ToPicklistValue(string value, string label, Apex.System.List<int> validFor) => new()
    {
        attributes = null,
        label = label ?? value,
        validFor = validFor ?? new Apex.System.List<int>(),
        value = value
    };
}
