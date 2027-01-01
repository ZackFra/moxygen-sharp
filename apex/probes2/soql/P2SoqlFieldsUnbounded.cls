@IsTest
private class P2SoqlFieldsUnbounded {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Database.query('SELECT FIELDS(ALL) FROM Account'); } catch (QueryException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected QueryException: Database.query(\'SELECT FIELDS(ALL) FROM Account\');'); }
    }
}
