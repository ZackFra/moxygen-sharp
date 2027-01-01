@IsTest
private class P2SoqlBadDynamic {
    @IsTest
    static void check() {
        { Boolean thrown = false; try { Database.query('SELECT NoSuchField__c FROM Account'); } catch (QueryException ex) { thrown = true; } Assert.isTrue(thrown, 'expected QueryException: Database.query(\'SELECT NoSuchField__c FROM Account\');'); }
    }
}
