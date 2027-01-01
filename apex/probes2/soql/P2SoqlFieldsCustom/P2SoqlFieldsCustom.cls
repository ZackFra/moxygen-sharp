@IsTest
private class P2SoqlFieldsCustom {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'w', Qty__c = 3);
        { Boolean thrown = false; try { Database.query('SELECT FIELDS(CUSTOM) FROM Widget__c LIMIT 200'); } catch (QueryException ex) { thrown = true; } Assert.isTrue(thrown, 'expected QueryException: SELECT FIELDS(CUSTOM) FROM Widget__c LIMIT 200'); }
    }
}
