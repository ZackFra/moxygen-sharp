using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Apex.System;

// Dynamic field access from user Apex rejects names the object does not have.
public partial class SObject
{
    private sealed class KnownNames
    {
        public readonly HashSet<string> Fields = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Parents = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Children = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly ConcurrentDictionary<(string, global::System.Type), KnownNames> Known = new();
    private HashSet<string> clearedParents;

    private KnownNames KnownFor()
    {
        if (ApiName == null || ApiName is "SObject" or "AggregateResult" or "Name" || ApiName.EndsWith("ChangeEvent", StringComparison.OrdinalIgnoreCase)) return null;
        if (Known.TryGetValue((ApiName, GetType()), out var hit)) return hit;
        var schema = SoqlCompat.FieldsOf(ApiName);
        if (schema == null || schema.Count < 5) return null;
        var names = new KnownNames();
        foreach (var pair in schema)
        {
            names.Fields.Add(pair.Key);
            var d = pair.Value.getDescribe();
            names.Fields.Add(d.getName());
            var rel = d.getRelationshipName();
            if (!string.IsNullOrEmpty(rel)) names.Parents.Add(rel);
            var n = d.getName();
            if (n.EndsWith("Id", StringComparison.OrdinalIgnoreCase) && n.Length > 2) names.Parents.Add(n[..^2]);
            if (n.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) names.Parents.Add(n[..^3] + "__r");
        }
        foreach (var child in SchemaCatalog.GetType(ApiName).getDescribe().getChildRelationships())
            if (child.getRelationshipName() is { } c) names.Children.Add(c);
        foreach (var p in GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!typeof(SObject).IsAssignableFrom(p.PropertyType) && !(p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(List<>))) names.Fields.Add(p.Name);
            names.Parents.Add(p.Name);
            names.Children.Add(p.Name);
        }
        names.Parents.Add("Owner");
        Known[(ApiName, GetType())] = names;
        return names;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CalledByUser()
    {
        for (var skip = 2; skip < 7; skip++)
        {
            var method = new StackFrame(skip, false).GetMethod();
            var type = method?.DeclaringType;
            if (type == null) return false;
            if (type == typeof(SObject)) continue;
            if (typeof(SObject).IsAssignableFrom(type)) return false;
            return ExceptionOrigin.IsUser(type.Assembly) && type.Namespace != "Moxygen" && !type.Name.StartsWith("Moxygen");
        }
        return false;
    }

    private void RequireKnownField(string name)
    {
        if (name.EndsWith("Address", StringComparison.OrdinalIgnoreCase) || name.Contains(' ')) return;
        var known = KnownFor();
        if (known != null && !known.Fields.Contains(name) && CalledByUser())
            throw new SObjectException($"Invalid field {name} for {ApiName}");
    }

    private void RequireKnownParent(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Contains('.')) return;
        var known = KnownFor();
        if (known != null && !known.Parents.Contains(name) && !fields.ContainsKey(name + "Id") && CalledByUser())
            throw new SObjectException($"Invalid relationship {name} for {ApiName}");
    }

    private void RequireKnownChild(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Contains('.')) return;
        if (ProjectNamespace.Prefix != null) name = ProjectNamespace.Local(name);
        var known = KnownFor();
        if (known != null && known.Children.Count > 0 && !known.Children.Contains(name) && CalledByUser())
            throw new SObjectException($"Invalid aggregate relationship {name} for {ApiName}");
    }

    private void NotePutParent(string name, SObject value)
    {
        NoteUserParent(name, value);
        if (value != null) clearedParents?.Remove(name);
        else if (name != null && CalledByUser()) (clearedParents ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(name);
    }
}
