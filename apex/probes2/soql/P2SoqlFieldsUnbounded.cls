@IsTest
private class P2SoqlFieldsUnbounded {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Database.query('SELECT FIELDS(ALL) FROM Account'); } catch (QueryException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected QueryException: Database.query(\'SELECT FIELDS(ALL) FROM Account\');'); }
    }
}
