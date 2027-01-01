@IsTest
private class P2SoqlBadDynamic {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Database.query('SELECT NoSuchField__c FROM Account'); } catch (QueryException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected QueryException: Database.query(\'SELECT NoSuchField__c FROM Account\');'); }
    }
}
