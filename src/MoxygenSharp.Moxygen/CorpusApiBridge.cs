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
        var query = LocalDatabase.QueryHandler;
        var count = LocalDatabase.CountHandler;
        LocalDatabase.QueryHandler = (q, b) => { CorpusApiRuntime.Prepare(q, b); return query(q, b); };
        LocalDatabase.CountHandler = (q, b) => { CorpusApiRuntime.Prepare(q, b); return count(q, b); };
    }
}
