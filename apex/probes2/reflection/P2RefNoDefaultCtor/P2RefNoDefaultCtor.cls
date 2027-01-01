@IsTest
private class P2RefNoDefaultCtor {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Type.forName('P2Thing').newInstance(); } catch (TypeException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected TypeException: Type.forName(\'P2Thing\').newInstance();'); }
    }
}
