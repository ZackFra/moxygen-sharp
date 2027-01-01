@IsTest
private class P2DecBadParse {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Decimal.valueOf('abc'); } catch (TypeException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected TypeException: Decimal.valueOf(\'abc\');'); }
        { Boolean thrown_ = false; try { Integer.valueOf('1.5'); } catch (TypeException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected TypeException: Integer.valueOf(\'1.5\');'); }
    }
}
