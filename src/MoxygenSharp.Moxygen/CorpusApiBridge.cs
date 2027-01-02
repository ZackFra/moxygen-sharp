using Apex.System;
using Moxygen;

namespace MoxygenSharp.Moxygen;

internal static class CorpusApiBridge
{
    public static void Install()
    {
        CorpusApiRuntime.Reset();
        SchemaCatalog.StoredInHandler = (name, id) => DataStore.getAllBySot(SchemaCatalog.GetType(name))?.containsKey(id) == true;
        CorpusApiRuntime.IsDeletedHandler = id => id != null && DataStore.isSoftDeleted(id);
        CorpusApiRuntime.PurgeHandler = id =>
        {
            DataStore.getAllBySot(SchemaCatalog.TypeFromId(id))?.remove(id);
            DataStore.restore(id);
        };
        Wide10BSort.RemoveView = (name, id) => DataStore.getAllBySot(SchemaCatalog.GetType(name))?.remove(id);
        var query = LocalDatabase.QueryHandler;
        var count = LocalDatabase.CountHandler;
        var fetch = SoqlCompat.Fetch;
        SoqlCompat.Fetch = (q, b) => { q = CorpusApiRuntime.ParticleDurableIds(q, ref b); CorpusApiRuntime.Prepare(q, b); return fetch(ScopeMine.Apply(q), Widen(b)); };
        var aggregate = LocalDatabase.AggregateHandler;
        var insert = LocalDatabase.InsertHandler;
        var upsert = LocalDatabase.UpsertHandler;
        LocalDatabase.QueryHandler = (q, b) => { q = CorpusApiRuntime.ParticleDurableIds(q, ref b); CorpusApiRuntime.Prepare(q, b); return query(ScopeMine.Apply(q), Widen(b)); };
        LocalDatabase.CountHandler = (q, b) => { q = CorpusApiRuntime.ParticleDurableIds(q, ref b); CorpusApiRuntime.Prepare(q, b); return count(ScopeMine.Apply(q), Widen(b)); };
        LocalDatabase.AggregateHandler = (q, b) => aggregate(ScopeMine.Apply(q), Widen(b));
        LocalDatabase.InsertHandler = (r, all) => insert(ReserveUserId(r), all);
        LocalDatabase.UpsertHandler = (r, all) => upsert(ReserveUserId(r), all);
    }

    private static Map<string, object> Widen(Map<string, object> binds)
    {
        if (binds == null || binds.Count == 0) return binds;
        var widened = new Map<string, object>();
        foreach (var pair in binds)
        {
            var value = ID.Widen(pair.Value);
            if (value is System.Collections.IEnumerable many and not string and not System.Collections.IDictionary)
            {
                var items = new List<object>();
                var changed = false;
                foreach (var item in many)
                {
                    var wide = ID.Widen(item);
                    changed |= !ReferenceEquals(wide, item);
                    items.Add(wide);
                }

                if (changed) value = items;
            }

            widened.put(pair.Key, value);
        }

        return widened;
    }

    // Saved records take Ids above the range that test code uses for fake Ids,
    // which also keeps the first saved User apart from the default user.
    private static List<SObject> ReserveUserId(List<SObject> records)
    {
        if (fflib_IDGenerator.fakeIdCount < Apex.System.Wide8ACompat.FirstSavedId && records?.Exists(r => r != null && r.Id == null) == true)
            fflib_IDGenerator.fakeIdCount = Apex.System.Wide8ACompat.FirstSavedId;
        return records;
    }
}
