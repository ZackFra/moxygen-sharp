@IsTest
private class P2SoqlFieldsUnbounded {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Database.query('SELECT FIELDS(ALL) FROM Account'); } catch (QueryException ex_) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected QueryException: Database.query(\'SELECT FIELDS(ALL) FROM Account\');'); }
    }
}
