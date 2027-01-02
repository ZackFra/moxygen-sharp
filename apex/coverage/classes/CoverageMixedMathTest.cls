@IsTest
private class CoverageMixedMathTest {
    private static Integer scale = 2;

    @IsTest
    static void decimalExpressionTimesMathResult() {
        Decimal value = 12.25;
        Integer cents = Integer.valueOf((value.abs() - value.abs().intValue()) * Math.pow(10, scale));
        Assert.areEqual(25, cents);
        Assert.areEqual(400, Integer.valueOf(Math.pow(10, scale) * (value.abs() - 8.25)));
        Assert.areEqual(6, Integer.valueOf((value.abs() - 0.25) / Math.sqrt(4)));
    }

    @IsTest
    static void otherOperandsKeepWorking() {
        Assert.areEqual(200, Math.pow(10, scale) * 2);
        Assert.areEqual(50, 100 / Math.sqrt(4));
        Assert.areEqual(-100, -Math.pow(10, scale));
        Assert.areEqual(101, 1 + Math.pow(10, scale));
        Assert.areEqual(99, Math.pow(10, scale) - 1);
        Assert.areEqual(9, Math.pow(Math.sqrt(9), 2) * 1);
        Assert.isTrue(('x' + Math.sqrt(4)).startsWith('x2'));
    }
}
