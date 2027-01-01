@IsTest
private class ControlFlowTest {
    @IsTest
    static void classifiesNumbers() {
        Assert.areEqual('negative', ControlFlow.classify(-1), 'negative');
        Assert.areEqual('zero', ControlFlow.classify(0), 'zero');
        Assert.areEqual('positive', ControlFlow.classify(2), 'positive');
    }

    @IsTest
    static void labelsSwitchCases() {
        Assert.areEqual('alpha', ControlFlow.label('A'), 'A');
        Assert.areEqual('beta', ControlFlow.label('B'), 'B');
        Assert.areEqual('other', ControlFlow.label('Z'), 'else');
    }

    @IsTest
    static void sumsWithWhile() {
        Assert.areEqual(15, ControlFlow.whileSum(5), '1..5');
    }

    @IsTest
    static void countsWithDoWhile() {
        Assert.areEqual(3, ControlFlow.doWhileCount(3), 'do while');
        Assert.areEqual(1, ControlFlow.doWhileCount(0), 'runs once');
    }

    @IsTest
    static void choosesTernaryBranches() {
        Assert.areEqual('yes', ControlFlow.ternary(true, 'yes', 'no'), 'true');
        Assert.areEqual('no', ControlFlow.ternary(false, 'yes', 'no'), 'false');
    }

    @IsTest
    static void countsNestedLoops() {
        Assert.areEqual(6, ControlFlow.nested(2, 3), '2 x 3');
    }

    @IsTest
    static void skipsAndBreaks() {
        List<Integer> values = ControlFlow.skipOdds(10);
        Assert.areEqual(3, values.size(), '0,2,4');
        Assert.areEqual(0, values[0], 'first even');
        Assert.areEqual(4, values[2], 'last even before break');
    }

    @IsTest
    static void findsFirstPrefix() {
        List<String> values = new List<String>{ 'beta', 'alpha', 'alpine' };
        Assert.areEqual('alpha', ControlFlow.firstMatch(values, 'al'), 'first alpha');
        Assert.areEqual(null, ControlFlow.firstMatch(values, 'zz'), 'missing');
    }

    @IsTest
    static void shortCircuitsBooleanLogic() {
        Boolean called = false;
        Boolean result = false && sideEffect();
        Assert.isFalse(result, 'and short circuit');
        Assert.isFalse(called, 'right side skipped');
    }

    static Boolean sideEffect() {
        return true;
    }

    @IsTest
    static void combinesConditions() {
        Assert.isTrue(ControlFlow.classify(1) == 'positive' && ControlFlow.classify(-1) == 'negative', 'both');
        Assert.isTrue(ControlFlow.label('A') == 'alpha' || ControlFlow.label('A') == 'beta', 'or');
    }

    @IsTest
    static void returnsEarlyFromLoops() {
        Assert.areNotEqual('alpine', ControlFlow.firstMatch(new List<String>{ 'alpha', 'alpine' }, 'al'), 'stops at first');
    }

    @IsTest
    static void handlesZeroLoops() {
        Assert.areEqual(0, ControlFlow.whileSum(0), 'while zero');
        Assert.areEqual(0, ControlFlow.nested(0, 4), 'nested zero');
    }
}
