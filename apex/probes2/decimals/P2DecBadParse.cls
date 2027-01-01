@IsTest
private class P2DecBadParse {
    @IsTest
    static void check() {
        { Boolean wasThrown = false; try { Decimal.valueOf('abc'); } catch (TypeException caughtEx) { wasThrown = true; } Assert.isTrue(wasThrown, 'expected TypeException: Decimal.valueOf(\'abc\');'); }
        { Boolean wasThrown = false; try { Integer.valueOf('1.5'); } catch (TypeException caughtEx) { wasThrown = true; } Assert.isTrue(wasThrown, 'expected TypeException: Integer.valueOf(\'1.5\');'); }
    }
}
