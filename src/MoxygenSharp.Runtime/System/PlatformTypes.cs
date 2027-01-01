namespace Apex.System;

public interface Comparator<in T>
{
    int compare(T a, T b);
}

public partial class AggregateResult
{
    private readonly Map<string, object> values = new();

    public object get(string field) => Find(field);
    public void put(string field, object value) => values.put(field, value);
    public Map<string, object> getPopulatedFieldsAsMap() => values.clone();
}
