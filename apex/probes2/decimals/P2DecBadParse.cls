@IsTest
private class P2DecBadParse {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Decimal.valueOf('abc'); } catch (TypeException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected TypeException: Decimal.valueOf(\'abc\');'); }
        { Boolean thrownFlag = false; try { Integer.valueOf('1.5'); } catch (TypeException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected TypeException: Integer.valueOf(\'1.5\');'); }
    }
}
