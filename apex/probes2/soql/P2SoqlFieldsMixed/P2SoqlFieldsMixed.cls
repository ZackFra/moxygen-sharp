@IsTest
private class P2SoqlFieldsMixed {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'w', Qty__c = 3);
        { Boolean thrown = false; try { Database.query('SELECT Name, FIELDS(CUSTOM) FROM Widget__c LIMIT 200'); } catch (QueryException ex) { thrown = true; } Assert.isTrue(thrown, 'expected QueryException: SELECT Name, FIELDS(CUSTOM) FROM Widget__c LIMIT 200'); }
    }
}
