@IsTest
private class P2RefNoDefaultCtor {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Type.forName('P2Thing').newInstance(); } catch (TypeException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected TypeException: Type.forName(\'P2Thing\').newInstance();'); }
    }
}
