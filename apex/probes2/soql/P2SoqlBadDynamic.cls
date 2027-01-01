@IsTest
private class P2SoqlBadDynamic {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Database.query('SELECT NoSuchField__c FROM Account'); } catch (QueryException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected QueryException: Database.query(\'SELECT NoSuchField__c FROM Account\');'); }
    }
}
