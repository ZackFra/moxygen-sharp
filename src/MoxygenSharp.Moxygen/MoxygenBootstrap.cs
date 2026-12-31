using System;
using Apex.SObjects;
using Apex.System;
using Moxygen;

namespace MoxygenSharp.Moxygen;

public static class MoxygenBootstrap
{
    private static bool initialized;

    public static void Initialize()
    {
        if (initialized)
        {
            return;
        }

        Test.Running = true;
        if (!ORM.isUnitTest_m())
        {
            throw new InvalidOperationException("Moxygen must start in unit-test mode so DML and SOQL use the in-memory database.");
        }

        LocalDatabase.QueryHandler = (query, binds) =>
            binds == null || binds.size() == 0
                ? MockDatabase.query(query)
                : MockDatabase.queryWithBinds(query, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
        LocalDatabase.CountHandler = (query, binds) =>
            binds == null || binds.size() == 0
                ? MockDatabase.countQuery(query)
                : MockDatabase.countQueryWithBinds(query, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
        LocalDatabase.InsertHandler = (records, allOrNone) => MockDatabase.doInsert(records, allOrNone);
        LocalDatabase.UpdateHandler = (records, allOrNone) => MockDatabase.doUpdate(records, allOrNone);
        LocalDatabase.UpsertHandler = (records, allOrNone) => MockDatabase.doUpsert(records, null, allOrNone);
        LocalDatabase.DeleteHandler = (records, allOrNone) => MockDatabase.doDelete(records, allOrNone);
        LocalDatabase.UndeleteHandler = (records, allOrNone) => MockDatabase.doUndelete(records, allOrNone);
        LocalDatabase.GetByIdHandler = id => DataStore.getById(id);

        var organization = new Organization();
        organization.Id = ID.valueOf("00D000000000001");
        organization.put("Name", "Moxygen Sharp");
        organization.FiscalYearStartMonth = 1;
        MockDatabase.doMockInsert(organization);

        initialized = true;
    }
}
