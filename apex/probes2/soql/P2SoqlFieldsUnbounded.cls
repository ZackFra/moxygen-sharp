@IsTest
private class P2SoqlFieldsUnbounded {
    @IsTest
    static void check() {
        { Boolean thrown = false; try { Database.query('SELECT FIELDS(ALL) FROM Account'); } catch (QueryException ex) { thrown = true; } Assert.isTrue(thrown, 'expected QueryException: Database.query(\'SELECT FIELDS(ALL) FROM Account\');'); }
    }
}
